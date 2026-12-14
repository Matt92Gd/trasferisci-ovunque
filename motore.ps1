# ==============================================================================
#  TRASFERISCI OVUNQUE - motore (nessuna finestra qui dentro)
#  Nasce da "trasferisci-server-wifi": stesso robocopy, ma senza percorsi fissi.
#
#  Regole di sicurezza, da non togliere:
#   - disco danneggiato (classe Fragile): copia in proprio, solo COPIA, mai SPOSTA.
#   - robocopy fa SOLO copie: mai /MIR, /PURGE, /MOV, /MOVE.
#   - i file gia' presenti e diversi non si toccano, salvo scelta esplicita.
#   - nello spostamento gli originali li toglie Motore.TogliOriginali, uno per uno,
#     solo dopo il controllo e solo se il controllo di TUTTO l'elemento e' riuscito.
#   - robocopy interrotto lascia file con la dimensione PIENA ma contenuto a meta':
#     la sola dimensione non prova niente, servono anche la data o il contenuto.
# ==============================================================================

if (-not ('Trasf.Motore' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Trasf {
    [StructLayout(LayoutKind.Sequential)]
    public struct IO_COUNTERS {
        public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct INFO_FILE {
        public uint Attr; public uint c1, c2, a1, a2, w1, w2;
        public uint Serial, SizeHigh, SizeLow, Links, IdxHigh, IdxLow;
    }

    public enum Stato { Nuovo, Uguale, Diverso }

    public class Voce {
        public string Rel; public long Len; public DateTime Mt;
        public Stato Stato; public long DLen; public DateTime DMt;
        public bool Parziale;   // avanzo di una nostra copia interrotta
        public bool Ok; public string Nota;
        public bool Rotto;      // illeggibile per colpa del disco
    }

    public class Avanzamento {
        public volatile bool Annulla; public volatile int File; public volatile string Corrente = "";
        long _b; public long Byte { get { return System.Threading.Interlocked.Read(ref _b); } }
        public void Piu(long n) { System.Threading.Interlocked.Add(ref _b, n); }
        public void Azzera() { System.Threading.Interlocked.Exchange(ref _b, 0); File = 0; Corrente = ""; }
    }

    public class Piano {
        public string Src, Dst; public bool SoloFile;
        public List<Voce> Voci = new List<Voce>();
        public List<string> Cartelle = new List<string>();
        public List<string> Errori = new List<string>();
        public int Collegamenti, FileEsclusi, CartelleEscluse;
        public HashSet<string> NomiFileEsclusi = new HashSet<string>(StringComparer.OrdinalIgnoreCase), NomiCartelleEscluse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Conta(Stato s) { int n = 0; foreach (Voce v in Voci) if (v.Stato == s) n++; return n; }
        public long Peso(Stato s) { long n = 0; foreach (Voce v in Voci) if (v.Stato == s) n += v.Len; return n; }
        public long PesoTotale { get { long n = 0; foreach (Voce v in Voci) n += v.Len; return n; } }
        public long FilePiuGrande { get { long m = 0; foreach (Voce v in Voci) if (v.Len > m) m = v.Len; return m; } }
        static long Su(long b, long c) { return c <= 0 ? b : (b + c - 1) / c * c; }
        // spazio che serve davvero, arrotondato ai blocchi del disco (pesa molto con tanti file piccoli)
        public long SpazioServe(long blocco, bool sostituisci) {
            long n = 0;
            foreach (Voce v in Voci) {
                if (v.Stato == Stato.Nuovo) n += Su(v.Len, blocco) - (v.Parziale ? Su(v.DLen, blocco) : 0);
                else if (v.Stato == Stato.Diverso && sostituisci) n += Math.Max(0, Su(v.Len, blocco) - Su(v.DLen, blocco));
            }
            return Math.Max(0, n);
        }
    }

    public class Disco {
        public string Nome, Etichetta, Formato, Tipo; public long Liberi, Totale; public double UsatoPct;
    }

    public static class Motore {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool GetDiskFreeSpaceExW(string d, out ulong avail, out ulong tot, out ulong free);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool GetDiskFreeSpaceW(string d, out uint sec, out uint bytes, out uint fc, out uint tc);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool GetVolumePathNameW(string f, StringBuilder v, uint n);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool GetVolumeInformationW(string r, StringBuilder n, uint nl, out uint ser, out uint mc, out uint fl, StringBuilder fs, uint fsl);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateFileW(string f, uint acc, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(IntPtr h, out INFO_FILE i);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern uint GetFinalPathNameByHandleW(IntPtr h, StringBuilder s, uint n, uint fl);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessIoCounters(IntPtr h, out IO_COUNTERS c);
        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(byte[] a, byte[] b, UIntPtr n);

        static readonly TimeSpan Tolleranza = TimeSpan.FromSeconds(2);   // FAT arrotonda le date a 2 secondi
        static readonly IntPtr NoHandle = new IntPtr(-1);

        public static string L(string p) {   // percorsi oltre 260 caratteri
            if (p.StartsWith(@"\\?\")) return p;
            return p.StartsWith(@"\\") ? @"\\?\UNC\" + p.Substring(2) : @"\\?\" + p;
        }
        internal static string Unisci(string a, string rel) { return rel.Length == 0 ? a : a.TrimEnd('\\') + "\\" + rel; }
        static bool DataUguale(DateTime a, DateTime b) { return (a - b).Duration() <= Tolleranza; }
        public static bool EsisteCartella(string p) { return Directory.Exists(L(p)); }

        public static long ByteScritti(System.Diagnostics.Process p) {
            try { IO_COUNTERS c; if (GetProcessIoCounters(p.Handle, out c)) return (long)c.WriteBytes; } catch { }
            return -1;
        }

        // Primo livello esistente del percorso (la destinazione puo' non esserci ancora)
        public static string Esistente(string p) {
            while (!String.IsNullOrEmpty(p) && !Directory.Exists(L(p))) {
                int i = p.TrimEnd('\\').LastIndexOf('\\');
                if (i < 2) return null;
                p = p.Substring(0, i); if (p.EndsWith(":")) p += "\\";
            }
            return String.IsNullOrEmpty(p) ? null : p;
        }

        // Percorso vero: scioglie lettere SUBST, dischi di rete mappati, collegamenti
        public static string PercorsoVero(string p) {
            string e = Esistente(p); if (e == null) return p;
            string resto = p.Length > e.Length ? p.Substring(e.Length).Trim('\\') : "";
            IntPtr h = CreateFileW(L(e), 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (h == NoHandle) return p;
            try {
                StringBuilder sb = new StringBuilder(32768);
                if (GetFinalPathNameByHandleW(h, sb, 32768, 0) == 0) return p;
                string r = sb.ToString();
                if (r.StartsWith(@"\\?\UNC\")) r = @"\\" + r.Substring(8); else if (r.StartsWith(@"\\?\")) r = r.Substring(4);
                return Unisci(r, resto);
            } finally { CloseHandle(h); }
        }

        static bool StessoFile(string a, string b) {
            IntPtr x = CreateFileW(L(a), 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (x == NoHandle) return false;
            try {
                IntPtr y = CreateFileW(L(b), 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
                if (y == NoHandle) return false;
                try {
                    INFO_FILE i, j;
                    if (!GetFileInformationByHandle(x, out i) || !GetFileInformationByHandle(y, out j)) return false;
                    return (i.IdxHigh | i.IdxLow) != 0 && i.Serial == j.Serial && i.IdxHigh == j.IdxHigh && i.IdxLow == j.IdxLow;
                } finally { CloseHandle(y); }
            } finally { CloseHandle(x); }
        }

        // [liberi, totale, blocco] oppure null se non raggiungibile
        public static long[] Spazio(string p) {
            string e = Esistente(p); if (e == null) return null;
            if (!e.EndsWith("\\")) e += "\\";
            ulong a, t, f; if (!GetDiskFreeSpaceExW(e, out a, out t, out f) || t == 0) return null;
            uint s, b, x, y; long c = 4096;
            if (GetDiskFreeSpaceW(Volume(p), out s, out b, out x, out y)) c = (long)s * b;
            return new long[] { (long)a, (long)t, c };
        }
        public static string Volume(string p) {
            string e = Esistente(p); if (e == null) return "";
            StringBuilder sb = new StringBuilder(1024);
            return GetVolumePathNameW(PercorsoVero(e), sb, 1024) ? sb.ToString() : e;
        }
        public static uint Seriale(string p) {
            StringBuilder n = new StringBuilder(261), fs = new StringBuilder(261); uint a, b, c;
            return GetVolumeInformationW(Volume(p), n, 261, out a, out b, out c, fs, 261) ? a : 0;
        }
        public static string Formato(string p) {
            StringBuilder n = new StringBuilder(261), fs = new StringBuilder(261); uint a, b, c;
            return GetVolumeInformationW(Volume(p), n, 261, out a, out b, out c, fs, 261) ? fs.ToString() : "";
        }

        public static Task<Disco[]> DischiAsync() { return Task.Run(() => Dischi()); }
        public static Disco[] Dischi() {
            List<Disco> r = new List<Disco>();
            foreach (DriveInfo d in DriveInfo.GetDrives()) {
                try {
                    if (d.DriveType == DriveType.CDRom || !d.IsReady || d.TotalSize == 0) continue;
                    Disco k = new Disco(); k.Nome = d.Name; k.Formato = d.DriveFormat;
                    k.Tipo = d.DriveType == DriveType.Network ? "Rete" : d.DriveType == DriveType.Removable ? "USB" : "Disco";
                    k.Etichetta = String.IsNullOrEmpty(d.VolumeLabel) ? k.Tipo : d.VolumeLabel;
                    k.Liberi = d.AvailableFreeSpace; k.Totale = d.TotalSize;
                    k.UsatoPct = Math.Round((k.Totale - k.Liberi) * 100.0 / k.Totale, 1);
                    r.Add(k);
                } catch { }
            }
            return r.ToArray();
        }

        // ------------------------------------------------------------- ANALISI (sola lettura)
        // finestre: "dal|al" in tick UTC, i periodi in cui NOI stavamo scrivendo in questa destinazione
        public static Task<Piano> AnalizzaAsync(string src, string dst, string[] nomi, string[] finestre, string[] escludi, Avanzamento a) {
            return Task.Run(() => Analizza(src, dst, nomi, finestre, escludi, a));
        }
        public static Piano Analizza(string src, string dst, string[] nomi, string[] finestre, Avanzamento a) { return Analizza(src, dst, nomi, finestre, null, a); }
        // Nomi da saltare, con * e ?, uguali per file e cartelle.
        static bool Escluso(string nome, string[] escludi) {
            if (escludi != null) foreach (string m in escludi) if (Somiglia(nome, m)) return true;
            return false;
        }
        public static bool Somiglia(string nome, string modello) {
            string r = "^" + System.Text.RegularExpressions.Regex.Escape(modello).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return System.Text.RegularExpressions.Regex.IsMatch(nome, r, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Singleline);
        }
        public static Piano Analizza(string src, string dst, string[] nomi, string[] finestre, string[] escludi, Avanzamento a) {
            Piano p = new Piano(); p.Src = src; p.Dst = dst; p.SoloFile = nomi != null && nomi.Length > 0;
            if (!Directory.Exists(L(src))) { p.Errori.Add("Origine non raggiungibile: " + src); return p; }
            HashSet<string> voluti = p.SoloFile ? new HashSet<string>(nomi, StringComparer.OrdinalIgnoreCase) : null;
            bool radice = Path.GetPathRoot(src).TrimEnd('\\').Equals(src.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            string mio = p.SoloFile ? null : PosizioneProgramma(src);
            Stack<string> pila = new Stack<string>(); pila.Push("");
            while (pila.Count > 0) {
                if (a.Annulla) return p;
                string rel = pila.Pop(); p.Cartelle.Add(rel);
                Dictionary<string, FileSystemInfo> la = new Dictionary<string, FileSystemInfo>(StringComparer.OrdinalIgnoreCase);
                try {
                    DirectoryInfo dd = new DirectoryInfo(L(Unisci(dst, rel)));
                    if (dd.Exists) foreach (FileSystemInfo f in dd.EnumerateFileSystemInfos()) la[f.Name] = f;
                } catch (Exception x) { p.Errori.Add("Destinazione non leggibile: " + Unisci(dst, rel) + " (" + x.Message + ")"); }
                try {
                    foreach (FileSystemInfo f in new DirectoryInfo(L(Unisci(src, rel))).EnumerateFileSystemInfos()) {
                        if (a.Annulla) return p;
                        bool cart = (f.Attributes & FileAttributes.Directory) != 0;
                        string r = rel.Length == 0 ? f.Name : rel + "\\" + f.Name;
                        if (p.SoloFile && (cart || !voluti.Contains(f.Name))) continue;
                        if (radice && cart && rel.Length == 0 && DiSistema(f.Name)) continue;
                        if (mio != null && rel.Equals(mio, StringComparison.OrdinalIgnoreCase) && DiLavoro(f.Name, cart)) continue;
                        if (!p.SoloFile && Escluso(f.Name, escludi)) { if (cart) { p.CartelleEscluse++; p.NomiCartelleEscluse.Add(f.Name); } else { p.FileEsclusi++; p.NomiFileEsclusi.Add(f.Name); } continue; }
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0) { p.Collegamenti++; continue; }
                        if (cart) { pila.Push(r); continue; }
                        Voce v = new Voce(); v.Rel = r; v.Len = ((FileInfo)f).Length; v.Mt = f.LastWriteTimeUtc;
                        FileSystemInfo g;
                        if (la.TryGetValue(f.Name, out g)) {
                            FileInfo gf = g as FileInfo;
                            v.DMt = g.LastWriteTimeUtc; v.DLen = gf == null ? 0 : gf.Length;
                            if (gf == null) { v.Stato = Stato.Diverso; v.Nota = "a destinazione c'è una cartella con questo nome"; }
                            else if (v.DLen == v.Len && DataUguale(v.Mt, v.DMt)) v.Stato = Stato.Uguale;
                            else if (ENostro(gf, finestre)) { v.Stato = Stato.Nuovo; v.Parziale = true; }
                            else v.Stato = Stato.Diverso;
                        }
                        p.Voci.Add(v); a.File++;
                    }
                } catch (Exception x) { p.Errori.Add("Cartella non leggibile: " + Unisci(src, rel) + " (" + x.Message + ")"); }
            }
            if (p.SoloFile) foreach (string n in nomi) {
                bool c = false; foreach (Voce v in p.Voci) if (v.Rel.Equals(n, StringComparison.OrdinalIgnoreCase)) { c = true; break; }
                if (!c) p.Errori.Add("File non trovato nell'origine: " + n);
            }
            return p;
        }
        // Cartella da cui gira questo programma. La coda e i registri li riscrive lui mentre copia: se la
        // cartella copiata contiene il programma, quei file si saltano, altrimenti risulterebbero "cambiati".
        public static string Programma = null;
        public static string PosizioneProgramma(string src) {   // null = non e' qui dentro; "" = e' proprio src
            if (string.IsNullOrEmpty(Programma)) return null;
            string s = PercorsoVero(src).TrimEnd('\\') + "\\", p = PercorsoVero(Programma).TrimEnd('\\') + "\\";
            return p.StartsWith(s, StringComparison.OrdinalIgnoreCase) ? p.Substring(s.Length).TrimEnd('\\') : null;
        }
        static bool DiLavoro(string n, bool cart) {
            return cart ? n.Equals("logs", StringComparison.OrdinalIgnoreCase)
                : n.Equals("queue.json", StringComparison.OrdinalIgnoreCase) || n.Equals("queue.json.tmp", StringComparison.OrdinalIgnoreCase)
                || n.Equals("danneggiati.txt", StringComparison.OrdinalIgnoreCase) || n.Equals("danneggiati.txt.tmp", StringComparison.OrdinalIgnoreCase);
        }
        static bool DiSistema(string n) {
            return n.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase) || n.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase);
        }
        // Avanzo nostro = scritto l'ultima volta mentre copiavamo noi, e nato dopo la nostra prima partenza.
        static bool ENostro(FileInfo f, string[] finestre) {
            if (finestre == null || finestre.Length == 0) return false;
            long m = f.LastWriteTimeUtc.Ticks, c = f.CreationTimeUtc.Ticks, s = TimeSpan.TicksPerSecond;
            if (c < Int64.Parse(finestre[0].Split('|')[0]) - 5 * s) return false;
            foreach (string w in finestre) {
                string[] q = w.Split('|');
                if (m >= Int64.Parse(q[0]) - 5 * s && m <= Int64.Parse(q[1]) + 15 * s) return true;
            }
            return false;
        }

        // Due elementi della coda che finirebbero nello stesso file: il secondo rovinerebbe il primo.
        public static string[] Scontri(Piano[] piani) {
            List<string> r = new List<string>();
            HashSet<string> visti = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Piano p in piani) {
                string b = PercorsoVero(p.Dst);
                foreach (Voce v in p.Voci) { string k = Unisci(b, v.Rel); if (!visti.Add(k)) r.Add(k); }
            }
            return r.ToArray();
        }

        public static int PulisciParziali(Piano p, string[] finestre) {
            int n = 0;
            foreach (Voce v in p.Voci) {
                if (v.Stato != Stato.Nuovo) continue;
                try {
                    FileInfo f = new FileInfo(L(Unisci(p.Dst, v.Rel)));
                    if (!f.Exists || (f.Length == v.Len && DataUguale(f.LastWriteTimeUtc, v.Mt)) || !ENostro(f, finestre)) continue;
                    f.Attributes = FileAttributes.Normal; f.Delete(); n++;
                } catch { }
            }
            return n;
        }

        // ------------------------------------------------------------- CONTROLLO
        static bool Atteso(Voce v, bool sost) { return v.Stato != Stato.Diverso || sost; }

        public static int Verifica(Piano p, bool sostituisci, bool completa, Avanzamento a) {
            int male = 0;
            foreach (Voce v in p.Voci) {
                v.Ok = false;
                if (a.Annulla) return -1;
                if (!Atteso(v, sostituisci)) continue;
                a.Corrente = v.Rel; a.File++;
                string s = Unisci(p.Src, v.Rel), d = Unisci(p.Dst, v.Rel);
                try {
                    FileInfo fs = new FileInfo(L(s)), fd = new FileInfo(L(d));
                    if (!fs.Exists) v.Nota = "l'originale non c'è più o non si legge";
                    else if (fs.Length != v.Len || fs.LastWriteTimeUtc != v.Mt) v.Nota = "l'originale è cambiato durante la copia";
                    else if (!fd.Exists) v.Nota = "non copiato";
                    else if (fd.Length != v.Len) v.Nota = "copia con dimensione diversa";
                    else if (StessoFile(s, d)) v.Nota = "origine e destinazione sono lo stesso file";
                    else if (completa || !DataUguale(fd.LastWriteTimeUtc, v.Mt)) {
                        if (StessoContenuto(s, d, a)) v.Ok = true;
                        else if (a.Annulla) return -1;
                        else v.Nota = "contenuto diverso dall'originale";
                    }
                    else v.Ok = true;
                } catch (Exception x) { v.Nota = x.Message; }
                if (v.Ok) v.Nota = null; else male++;
            }
            return male;
        }

        static int Riempi(FileStream f, byte[] b) {
            int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; return n;
        }
        static bool StessoContenuto(string s, string d, Avanzamento a) {
            byte[] x = new byte[1 << 20], y = new byte[1 << 20];
            using (FileStream f = new FileStream(L(s), FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.SequentialScan))
            using (FileStream g = new FileStream(L(d), FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.SequentialScan)) {
                while (true) {
                    if (a.Annulla) return false;
                    Task<int> t = Task.Run(() => Riempi(f, x));
                    int n; try { n = Riempi(g, y); } finally { t.Wait(); }
                    if (t.Result != n || memcmp(x, y, (UIntPtr)(uint)n) != 0) return false;
                    if (n == 0) return true;
                    a.Piu(n);
                }
            }
        }

        // ------------------------------------------------------------- SPOSTAMENTO: toglie gli originali controllati
        public static int TogliOriginali(Piano p, Avanzamento a, List<string> nonTolti) {
            int n = 0;
            foreach (Voce v in p.Voci) {
                if (a.Annulla) return n;
                if (!v.Ok) continue;
                a.Corrente = v.Rel;
                try {
                    FileInfo fs = new FileInfo(L(Unisci(p.Src, v.Rel))), fd = new FileInfo(L(Unisci(p.Dst, v.Rel)));
                    if (!fd.Exists || fd.Length != v.Len) { nonTolti.Add(v.Rel + ": la copia non è più raggiungibile"); continue; }
                    if (!fs.Exists || fs.Length != v.Len || fs.LastWriteTimeUtc != v.Mt) { nonTolti.Add(v.Rel + ": l'originale è cambiato dopo il controllo"); continue; }
                    if ((fs.Attributes & FileAttributes.ReadOnly) != 0) fs.Attributes &= ~FileAttributes.ReadOnly;
                    fs.Delete(); n++;
                } catch (Exception x) { nonTolti.Add(v.Rel + ": " + x.Message); }
            }
            if (!p.SoloFile) {
                List<string> c = new List<string>(p.Cartelle);
                c.Sort((i, j) => j.Length.CompareTo(i.Length));   // prima le piu' interne
                foreach (string r in c) {
                    if (a.Annulla) return n;
                    try {
                        DirectoryInfo d = new DirectoryInfo(L(Unisci(p.Src, r)));
                        if (!d.Exists || !Directory.Exists(L(Unisci(p.Dst, r)))) continue;
                        bool vuota = true; foreach (FileSystemInfo f in d.EnumerateFileSystemInfos()) { vuota = false; break; }
                        if (!vuota) continue;
                        if ((d.Attributes & FileAttributes.ReadOnly) != 0) d.Attributes &= ~FileAttributes.ReadOnly;
                        d.Delete(false);   // mai ricorsivo: se non e' vuota, Windows rifiuta
                    } catch { }
                }
            }
            return n;
        }
    }

    // ================================================================= DISCO DANNEGGIATO
    // Un file alla volta, senza riprovare. Prima di leggere un file ne scrive il nome nel registro: se il PC
    // si blocca, alla ripresa quel file viene saltato. La copia nasce con un nome provvisorio e prende quello
    // vero solo quando e' intera. Dal disco di origine si legge ogni file una volta sola.
    public class Fragile {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string f, uint acc, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(Microsoft.Win32.SafeHandles.SafeFileHandle h, IntPtr b, int n, out int letti, IntPtr o);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileExW(string a, string b, uint f);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint acc, bool inh, uint id);
        [DllImport("kernel32.dll")] static extern bool CancelSynchronousIo(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        public static int Attesa = 30;          // secondi senza risposta prima di rinunciare a un file
        public static int AttesaAnnullo = 15;   // secondi concessi a Windows per lasciar perdere la lettura
        public static int LentezzaMax = 120;    // secondi totali di letture lentissime concessi a un file
        public static Dictionary<string, int> Guasti = null;   // solo per le prove: guasti finti

        const int Pezzo = 262144;
        readonly Piano p; readonly bool sost, riprova; readonly string registro; readonly Avanzamento a;
        readonly object chiave = new object();
        Dictionary<string, string> rotti; StreamWriter reg; FileStream regFs; string firma, baseRel;
        volatile bool leggendo, scaduto, abbandonato, annullaIO; long battito; uint idThread; Voce ora;
        public volatile bool Finito; public volatile string Esito = "";   // FINITO ANNULLATO SCOLLEGATO BLOCCATO PIENO ERRORE
        public volatile string Messaggio = ""; long fatti;
        public long Byte { get { return System.Threading.Interlocked.Read(ref fatti); } }
        public double FermoDa { get { return (DateTime.UtcNow.Ticks - System.Threading.Interlocked.Read(ref battito)) / 1e7; } }

        public Fragile(Piano p, bool sost, bool riprova, string registro, Avanzamento a) {
            this.p = p; this.sost = sost; this.riprova = riprova; this.registro = registro; this.a = a;
        }

        // ---- registro: "LEGGO" senza "CHIUSO" dopo = il PC si e' fermato li'
        static void Identita(string src, out string firma, out string rel) {
            string vero = Motore.PercorsoVero(src).TrimEnd('\\'), vol = Motore.Volume(src); uint s = Motore.Seriale(src);
            firma = s == 0 ? "" : s.ToString("X8");   // il disco si riconosce anche se cambia lettera
            rel = s != 0 && (vero + "\\").StartsWith(vol, StringComparison.OrdinalIgnoreCase) ? (vero + "\\").Substring(vol.Length).TrimEnd('\\') : vero;
        }
        static string Chiave(string firma, string rel, Voce v) {
            return (firma + "|" + (rel.Length == 0 ? "" : rel + "\\") + v.Rel + "|" + v.Len + "|" + v.Mt.Ticks).ToLowerInvariant();
        }
        static Dictionary<string, string> Leggi(string f) {
            Dictionary<string, string> r = new Dictionary<string, string>(); string aperto = null;
            if (!File.Exists(f)) return r;
            foreach (string riga in File.ReadAllLines(f, Encoding.UTF8)) {
                string[] q = riga.Replace("\0", "").Split('\t');
                if (q.Length < 2) continue;
                if (q[0] == "LEGGO") aperto = q[1];
                else if (q[0] == "CHIUSO") { if (aperto == q[1]) aperto = null; }
                else if (q[0] == "BUONO") { r.Remove(q[1]); if (aperto == q[1]) aperto = null; }
                else if (q[0] == "ROTTO" && q.Length > 2) { r[q[1]] = q[2]; if (aperto == q[1]) aperto = null; }
            }
            if (aperto != null) r[aperto] = "il PC si è spento o bloccato mentre lo leggevo";
            return r;
        }
        public static int GiaSegnati(Piano p, string registro) {
            Dictionary<string, string> r = Leggi(registro); if (r.Count == 0) return 0;
            string f, b; Identita(p.Src, out f, out b); int n = 0;
            foreach (Voce v in p.Voci) if (v.Stato != Stato.Uguale && r.ContainsKey(Chiave(f, b, v))) n++;
            return n;
        }
        void Scrivi(string tipo, Voce v, string motivo, bool subito) {
            lock (chiave) {
                if (reg == null) return;
                reg.Write(tipo + "\t" + Chiave(firma, baseRel, v) + "\t" + motivo.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') + "\r\n");
                reg.Flush(); if (subito) regFs.Flush(true);
            }
        }
        void Segna(Voce v, string motivo) { v.Rotto = true; v.Nota = motivo; Scrivi("ROTTO", v, motivo, true); }
        void ChiudiRegistro() { lock (chiave) { if (reg != null) { try { reg.Dispose(); } catch { } reg = null; } } }

        // ---- avvio e sorveglianza: Controlla() va chiamata spesso da fuori
        public void Avvia() {
            Identita(p.Src, out firma, out baseRel);
            rotti = Leggi(registro);
            // riscrive il registro pulito, a fianco e poi scambiato
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, string> k in rotti) sb.Append("ROTTO\t" + k.Key + "\t" + k.Value + "\r\n");
            string t = registro + ".tmp";
            using (FileStream f = new FileStream(t, FileMode.Create)) { byte[] b = Encoding.UTF8.GetBytes(sb.ToString()); f.Write(b, 0, b.Length); f.Flush(true); }
            if (!MoveFileExW(Motore.L(t), Motore.L(registro), 9)) throw new IOException("non riesco a scrivere " + registro);
            regFs = new FileStream(registro, FileMode.Append, FileAccess.Write, FileShare.Read);
            reg = new StreamWriter(regFs, new UTF8Encoding(false));
            Batti(false);
            System.Threading.Thread th = new System.Threading.Thread(Lavora); th.IsBackground = true; th.Start();
        }
        void Batti(bool lettura) { System.Threading.Interlocked.Exchange(ref battito, DateTime.UtcNow.Ticks); leggendo = lettura; }
        void Annulla() {
            annullaIO = true; if (idThread == 0) return;
            IntPtr h = OpenThread(1, false, idThread); if (h != IntPtr.Zero) { CancelSynchronousIo(h); CloseHandle(h); }
        }
        void Abbandona(string esito) { abbandonato = true; Esito = esito; ChiudiRegistro(); Finito = true; }
        public void Controlla() {
            if (Finito) return;
            double s = FermoDa; Voce v = ora;
            if (a.Annulla) {
                if (s > 2) Annulla();
                if (s > 10) { if (leggendo && v != null) Segna(v, "il disco si è bloccato mentre lo leggevo"); Abbandona("ANNULLATO"); }
                return;
            }
            int max = leggendo ? Attesa : Math.Max(Attesa, 60);
            if (s <= max) return;
            scaduto = true; Annulla();
            if (s <= max + AttesaAnnullo) return;
            if (leggendo && v != null) { Segna(v, "il disco si è bloccato mentre lo leggevo"); Abbandona("BLOCCATO"); }
            else Abbandona("SCOLLEGATO");
        }

        static bool ErroreDisco(int e) { return e == 23 || e == 25 || e == 27 || e == 30 || e == 483 || e == 1117 || e == 1392 || e == 1393; }
        static string Testo(int e) {
            if (e == 23) return "dati illeggibili (settore rovinato)";
            if (e == 1117 || e == 483) return "errore del disco (" + e + ")";
            return new System.ComponentModel.Win32Exception(e).Message.Trim() + " (" + e + ")";
        }

        void Lavora() {
            idThread = GetCurrentThreadId();
            IntPtr grezzo = Marshal.AllocHGlobal(Pezzo + 4096), buf = new IntPtr((grezzo.ToInt64() + 4095) / 4096 * 4096);
            byte[] byt = new byte[Pezzo]; string esito = "FINITO";
            try {
                foreach (string c in p.Cartelle) {
                    Batti(false); DirectoryInfo d = Directory.CreateDirectory(Motore.L(Motore.Unisci(p.Dst, c)));
                    foreach (FileInfo f in d.GetFiles("~trasf_*.~incompleto")) { try { f.Attributes = FileAttributes.Normal; f.Delete(); } catch { } }   // avanzi nostri
                }
                foreach (Voce v in p.Voci) {
                    if (abbandonato) return;
                    if (a.Annulla) { esito = "ANNULLATO"; break; }
                    if (v.Stato == Stato.Uguale) { v.Ok = true; continue; }
                    if (v.Stato == Stato.Diverso && !sost) continue;
                    long prima = Byte; string m;
                    if (!riprova && rotti.TryGetValue(Chiave(firma, baseRel, v), out m)) { v.Rotto = true; v.Nota = "saltato, già segnato: " + m; }
                    else {
                        a.Corrente = v.Rel; scaduto = false; annullaIO = false; ora = v;
                        esito = Uno(v, buf, byt);
                        ora = null;
                        if (abbandonato) return;
                        if (esito != "FINITO") break;
                    }
                    System.Threading.Interlocked.Exchange(ref fatti, prima + v.Len); a.File++;
                }
                if (esito == "FINITO") foreach (string c in p.Cartelle) try {
                    Batti(false); DirectoryInfo s = new DirectoryInfo(Motore.L(Motore.Unisci(p.Src, c))), d = new DirectoryInfo(Motore.L(Motore.Unisci(p.Dst, c)));
                    d.CreationTimeUtc = s.CreationTimeUtc; d.LastWriteTimeUtc = s.LastWriteTimeUtc;
                } catch { }
            } catch (Exception x) {
                if (abbandonato) return;
                Messaggio = x.Message; esito = Motore.EsisteCartella(p.Dst) ? "ERRORE" : "SCOLLEGATO";
            } finally { Marshal.FreeHGlobal(grezzo); }
            if (abbandonato) return;
            ChiudiRegistro(); Esito = esito; Finito = true;
        }

        // Copia un file. "FINITO" = si puo' passare al prossimo (anche se questo non e' riuscito).
        string Uno(Voce v, IntPtr buf, byte[] byt) {
            string s = Motore.L(Motore.Unisci(p.Src, v.Rel)), d = Motore.L(Motore.Unisci(p.Dst, v.Rel));
            string tmp = d.Substring(0, d.LastIndexOf('\\') + 1) + "~trasf_" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".~incompleto";
            Scrivi("LEGGO", v, "", true);
            int err = 0; double durata = 0, lente = 0; long tot = 0; string altro = null; bool intero = false;
            FileAttributes att = FileAttributes.Normal; DateTime nato = v.Mt;
            try {
                Batti(true); DateTime t0 = DateTime.UtcNow;
                using (Microsoft.Win32.SafeHandles.SafeFileHandle h = CreateFileW(s, 0x80000000, 1, IntPtr.Zero, 3, 0x28000000, IntPtr.Zero)) {
                    if (h.IsInvalid) { err = Marshal.GetLastWin32Error(); durata = (DateTime.UtcNow - t0).TotalSeconds; }
                    else {
                        FileInfo fi = new FileInfo(s); att = fi.Attributes; nato = fi.CreationTimeUtc;
                        if (fi.Length != v.Len || fi.LastWriteTimeUtc != v.Mt) altro = "l'originale è cambiato durante la copia";
                        else {
                            Batti(false);
                            using (FileStream o = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096)) {
                                while (tot < v.Len) {
                                    if (abbandonato || a.Annulla) break;
                                    int n; Batti(true); t0 = DateTime.UtcNow;
                                    err = LeggiPezzo(h, v, tot, buf, out n); durata = (DateTime.UtcNow - t0).TotalSeconds;
                                    if (abbandonato || err != 0) break;
                                    if (n == 0) { altro = "il file è più corto del previsto"; break; }
                                    if (durata > 3) { lente += durata; if (lente > LentezzaMax) { scaduto = true; err = 121; break; } }
                                    Batti(false); Marshal.Copy(buf, byt, 0, n); o.Write(byt, 0, n); tot += n;
                                    System.Threading.Interlocked.Add(ref fatti, n);
                                }
                                if (tot == v.Len && err == 0 && altro == null) { Batti(false); o.Flush(true); intero = true; }
                            }
                        }
                    }
                }
                if (abbandonato) { Cancella(tmp); return "FINITO"; }
                if (intero) {
                    Batti(false);
                    File.SetCreationTimeUtc(tmp, nato); File.SetLastWriteTimeUtc(tmp, v.Mt);
                    if (sost && File.Exists(d)) File.SetAttributes(d, FileAttributes.Normal);
                    if (!MoveFileExW(tmp, d, sost ? 9u : 8u)) {
                        int e = Marshal.GetLastWin32Error(); Cancella(tmp); Scrivi("CHIUSO", v, "", false);
                        if (!Motore.EsisteCartella(p.Dst)) return "SCOLLEGATO";
                        v.Nota = "non riesco a dargli il nome definitivo: " + Testo(e); return "FINITO";
                    }
                    FileAttributes tieni = att & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive);
                    try { File.SetAttributes(d, tieni == 0 ? FileAttributes.Normal : tieni); } catch { }
                    v.Ok = new FileInfo(d).Length == v.Len; if (!v.Ok) v.Nota = "copia con dimensione diversa";
                    Scrivi(v.Ok ? "BUONO" : "CHIUSO", v, "", false);
                    return "FINITO";
                }
            } catch (Exception x) {   // qui arrivano i guai della DESTINAZIONE
                if (abbandonato) return "FINITO";
                int e = Marshal.GetHRForException(x) & 0xFFFF;
                Cancella(tmp); Scrivi("CHIUSO", v, "", false);
                if (a.Annulla) return "ANNULLATO";
                if (e == 112 || e == 39) return "PIENO";
                if (!Motore.EsisteCartella(p.Dst) || !Motore.EsisteCartella(p.Src)) return "SCOLLEGATO";
                v.Nota = x.Message; return "FINITO";
            }
            Cancella(tmp);
            if (a.Annulla) { if (err != 0 && durata > 5) Segna(v, "il disco si è bloccato mentre lo leggevo"); else Scrivi("CHIUSO", v, "", false); return "ANNULLATO"; }
            if (scaduto) { Segna(v, err == 121 ? "lettura lentissima, probabile zona rovinata" : "il disco non rispondeva mentre lo leggevo"); return Motore.EsisteCartella(p.Src) ? "FINITO" : "SCOLLEGATO"; }
            if (err != 0) {
                if (ErroreDisco(err)) Segna(v, Testo(err));
                Batti(true);
                if (!Motore.EsisteCartella(p.Src)) {   // staccato: se si era piantato, la colpa e' di questo file
                    if (!v.Rotto) { if (durata > 5) Segna(v, "il disco si è bloccato mentre lo leggevo"); else Scrivi("CHIUSO", v, "", false); }
                    return "SCOLLEGATO";
                }
                if (!v.Rotto) { v.Nota = Testo(err); Scrivi("CHIUSO", v, "", false); }
                return "FINITO";
            }
            v.Nota = altro; Scrivi("CHIUSO", v, "", false); return "FINITO";
        }
        static void Cancella(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
        int LeggiPezzo(Microsoft.Win32.SafeHandles.SafeFileHandle h, Voce v, long da, IntPtr buf, out int n) {
            n = 0; int g;
            if (Guasti != null && da >= v.Len / 2 && Guasti.TryGetValue(v.Rel, out g)) {
                if (g > 0) return g;
                if (g == -1) { while (!annullaIO) System.Threading.Thread.Sleep(20); return 995; }
                System.Threading.Thread.Sleep(600000); return 995;
            }
            return ReadFile(h, buf, Pezzo, out n, IntPtr.Zero) ? 0 : Marshal.GetLastWin32Error();
        }
    }
}
'@
}
[Trasf.Motore]::Programma = $PSScriptRoot

function Format-Size {
    param([long]$Bytes)
    if ($Bytes -lt 0) { return 'da contare' }
    if ($Bytes -ge 1TB) { return ('{0:N2} TB' -f ($Bytes / 1TB)) }
    if ($Bytes -ge 1GB) { return ('{0:N2} GB' -f ($Bytes / 1GB)) }
    if ($Bytes -ge 1MB) { return ('{0:N1} MB' -f ($Bytes / 1MB)) }
    if ($Bytes -ge 1KB) { return ('{0:N1} KB' -f ($Bytes / 1KB)) }
    return "$Bytes B"
}

function Set-KeepAwake {
    param([bool]$Enable)
    $f = if ($Enable) { [uint32]'0x80000001' } else { [uint32]'0x80000000' }
    [void][Trasf.Motore]::SetThreadExecutionState($f)
}

# Ripulisce un percorso scritto o incollato. Restituisce '' se non e' un percorso completo.
function ConvertTo-PercorsoPulito {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return '' }
    $p = $Path.Trim().Trim('"').Trim() -replace '/', '\'
    if ($p -match '^[A-Za-z]:$') { $p += '\' }
    if ($p -notmatch '^[A-Za-z]:\\' -and $p -notmatch '^\\\\[^\\?.]+\\[^\\]+') { return '' }
    try { $p = [System.IO.Path]::GetFullPath($p) } catch { return '' }
    if ($p -match '^[A-Za-z]:\\$') { return $p.ToUpper() }
    return $p.TrimEnd('\')
}

# "*.tmp; node_modules" -> elenco di nomi. Errore non vuoto = scritto male, meglio fermarsi che indovinare.
function ConvertTo-Esclusioni {
    param([string]$Testo)
    $n = @($Testo -split '[;\r\n]' | ForEach-Object { $_.Trim().Trim('"').Trim() } | Where-Object { $_ } | Select-Object -Unique)
    $e = ''
    foreach ($x in $n) {
        if ($x -match '[\\/:|<>"]') { $e = "Scrivi solo il nome, senza percorso: $x" }
        elseif ($x -match '^[*?.]+$') { $e = "Così escluderesti tutto: $x" }
    }
    [PSCustomObject]@{ Nomi = $n; Errore = $e }
}

function Test-IsRadice {
    param([string]$Path)
    return ($Path -match '^[A-Za-z]:\\?$' -or $Path -match '^\\\\[^\\]+\\[^\\]+\\?$')
}

function Test-IsSubPath {
    param([string]$Figlio, [string]$Padre)
    $c = $Figlio.TrimEnd('\') + '\'; $p = $Padre.TrimEnd('\') + '\'
    return $c.StartsWith($p, [System.StringComparison]::OrdinalIgnoreCase)
}

# Controlli fatti prima di accodare. Restituisce il motivo del rifiuto, oppure ''.
function Test-Coppia {
    param([string]$Src, [string]$Dst, [string]$OpMode, [bool]$SoloFile)
    $vs = [Trasf.Motore]::PercorsoVero($Src); $vd = [Trasf.Motore]::PercorsoVero($Dst)
    if ($vs.TrimEnd('\') -ieq $vd.TrimEnd('\')) { return "Origine e destinazione sono la stessa cartella:`n$Src" }
    if (-not $SoloFile -and (Test-IsSubPath $vd $vs)) { return "La destinazione si trova dentro la cartella di partenza:`n$Src" }
    if (-not $SoloFile -and $OpMode -eq 'MOVE' -and (Test-IsRadice $Src)) { return "Per sicurezza non si può SPOSTARE un disco intero ($Src). Usa COPIA, oppure scegli le singole cartelle." }
    if (-not $SoloFile -and $OpMode -eq 'MOVE' -and $null -ne [Trasf.Motore]::PosizioneProgramma($Src)) { return "Questa cartella contiene Trasferisci Ovunque, che adesso è aperto: non può spostare sé stesso. Usa COPIA.`n$Src" }
    if ($null -eq [Trasf.Motore]::Esistente($Dst)) { return "La destinazione non è raggiungibile (disco scollegato o rete assente?):`n$Dst" }
    return ''
}

function New-Lavoro {
    param([string]$Kind, [string]$SourcePath, [string[]]$FileNames = @(), [string]$DestPath, [string]$OpMode = 'COPY',
          [string]$SpeedMode = 'NORMAL', [bool]$Completo = $false, [long]$Bytes = -1, [string[]]$Escludi = @())
    $q = { param($p) if ($p -match '^\\\\([^\\]+)') { $matches[1] } else { $p.Substring(0, 2) } }
    [PSCustomObject]@{
        Id = [guid]::NewGuid().ToString(); Kind = $Kind; SourcePath = $SourcePath; FileNames = @($FileNames); DestPath = $DestPath
        OpMode = $OpMode; SpeedMode = $SpeedMode; Completo = $Completo; Conflitti = 'LASCIA'; Finestre = @(); Bytes = $Bytes; Escludi = @($Escludi | Where-Object { $_ }); Riprova = $false
        TipoLabel = if ($Kind -eq 'Folder') { 'Cartella' } elseif ($FileNames.Count -eq 1) { 'File' } else { "File ($($FileNames.Count))" }
        OrigineLabel = if ($Kind -eq 'Folder') { $SourcePath } elseif ($FileNames.Count -eq 1) { Join-Path $SourcePath $FileNames[0] } else { "$($FileNames.Count) file da $SourcePath" }
        DestLabel = $DestPath; AzioneLabel = if ($OpMode -eq 'MOVE') { 'SPOSTA' } else { 'COPIA' }
        PercorsoLabel = "$(& $q $SourcePath) $([char]0x2192) $(& $q $DestPath)"
        SizeLabel = Format-Size $Bytes; Stato = 'In attesa'
    }
}

# ------------------------------------------------------------------ coda e impostazioni su disco
function Write-FileSicuro {   # scrive a fianco e poi scambia: un blackout non lascia il file a meta'
    param([string]$Path, [string]$Testo)
    $tmp = "$Path.tmp"
    [System.IO.File]::WriteAllText($tmp, $Testo, (New-Object System.Text.UTF8Encoding $true))
    if (Test-Path -LiteralPath $Path) { [System.IO.File]::Replace($tmp, $Path, [NullString]::Value) } else { [System.IO.File]::Move($tmp, $Path) }
}

function Save-QueueState {
    param([object[]]$QueueItems = @(), [Parameter(Mandatory)][string]$QueuePath)
    $resto = @($QueueItems | Where-Object { $null -ne $_ -and $_.Stato -notlike 'Completato*' })
    if ($resto.Count -eq 0) { if (Test-Path -LiteralPath $QueuePath) { Remove-Item -LiteralPath $QueuePath -Force }; return }
    Write-FileSicuro $QueuePath (ConvertTo-Json -InputObject @($resto | Select-Object Kind, SourcePath, FileNames, DestPath, OpMode, SpeedMode, Completo, Conflitti, Finestre, Bytes, Escludi) -Depth 4)
}

function Load-QueueState {
    param([Parameter(Mandatory)][string]$QueuePath)
    if (-not (Test-Path -LiteralPath $QueuePath -PathType Leaf)) { return }
    try { $dati = Get-Content -LiteralPath $QueuePath -Raw -Encoding UTF8 | ConvertFrom-Json } catch { return }
    foreach ($q in @($dati)) {
        if ($null -eq $q -or -not (ConvertTo-PercorsoPulito $q.SourcePath) -or -not (ConvertTo-PercorsoPulito $q.DestPath)) { continue }
        $j = New-Lavoro -Kind $(if ($q.Kind -eq 'Files') { 'Files' } else { 'Folder' }) -SourcePath $q.SourcePath -FileNames @($q.FileNames | Where-Object { $_ }) `
            -DestPath $q.DestPath -OpMode $(if ($q.OpMode -eq 'MOVE' -and $q.SpeedMode -ne 'DAMAGED') { 'MOVE' } else { 'COPY' }) `
            -SpeedMode $(if ($q.SpeedMode -in 'GENTLE', 'FAST', 'DAMAGED') { $q.SpeedMode } else { 'NORMAL' }) -Completo ([bool]$q.Completo) -Bytes ([long]$q.Bytes) -Escludi @($q.Escludi | Where-Object { $_ })
        $j.Conflitti = if ($q.Conflitti -eq 'SOSTITUISCI') { 'SOSTITUISCI' } else { 'LASCIA' }
        $j.Finestre = @($q.Finestre | Where-Object { $_ -match '^\d+\|\d+$' })
        $j
    }
}

# ------------------------------------------------------------------ robocopy
function Format-RobocopyPath {
    param([string]$Path)
    if ($Path -match '^[A-Za-z]:\\?$') { return "$($Path.Substring(0, 2))\." }
    return $Path.TrimEnd('\')
}

function Build-RobocopyArgs {
    param([Parameter(Mandatory)]$Job, [string[]]$Nomi = @(), [Parameter(Mandatory)][string]$LogFile, $Piano)
    $a = New-Object System.Collections.Generic.List[string]
    $a.Add((Format-RobocopyPath $Job.SourcePath)); $a.Add((Format-RobocopyPath $Job.DestPath))
    if ($Job.Kind -eq 'Files') { foreach ($n in $Nomi) { $a.Add($n) } }
    else {
        $a.Add('/E')
        if (Test-IsRadice $Job.SourcePath) {
            $r = $Job.SourcePath.TrimEnd('\')
            $a.Add('/XD'); $a.Add("$r\`$RECYCLE.BIN"); $a.Add("$r\System Volume Information")
        }
        if (@($Job.Escludi).Count) {
            # Robocopy guarda anche i nomi corti di Windows: con *.htm scarterebbe pure i .html. Quindi gli si
            # danno i nomi esatti trovati dall'analisi; i modelli solo se i nomi non stanno nella riga di comando
            # (se ne scartasse uno di troppo, il controllo finale lo segnala).
            $xf = @($Piano.NomiFileEsclusi); $xd = @($Piano.NomiCartelleEscluse)
            if ((($xf + $xd) -join '   ').Length -gt 20000) { $xf = $xd = @($Job.Escludi) }
            if ($xf.Count) { $a.Add('/XF'); foreach ($o in $xf) { $a.Add($o) } }
            if ($xd.Count) { $a.Add('/XD'); foreach ($o in $xd) { $a.Add($o) } }
        }
        $mio = [Trasf.Motore]::PosizioneProgramma($Job.SourcePath)
        if ($null -ne $mio) {   # gli stessi file di lavoro saltati nell'analisi
            $q = $Job.SourcePath.TrimEnd('\') + $(if ($mio) { "\$mio" })
            foreach ($o in '/XF', "$q\queue.json", "$q\queue.json.tmp", "$q\danneggiati.txt", "$q\danneggiati.txt.tmp", '/XD', "$q\logs") { $a.Add($o) }
        }
    }
    foreach ($o in '/COPY:DAT', '/DCOPY:DAT', '/XJ', '/FFT', '/BYTES', '/NDL', '/NP', '/NJH', '/R:3', '/W:5') { $a.Add($o) }
    # Senza il permesso di sostituire, robocopy copia solo i file che di la' non esistono affatto
    if ($Job.Conflitti -ne 'SOSTITUISCI') { foreach ($o in '/XC', '/XN', '/XO') { $a.Add($o) } }
    if ($Job.SpeedMode -eq 'FAST') { $a.Add('/MT:8') } elseif ($Job.SpeedMode -eq 'GENTLE') { $a.Add('/IPG:15') }
    if ($Job.SpeedMode -ne 'FAST' -or $Job.OpMode -eq 'MOVE') { $a.Add('/J') }
    $a.Add("/UNILOG+:$LogFile")
    return $a.ToArray()
}

function ConvertTo-RobocopyArgString {
    param([string[]]$ArgList)
    return (($ArgList | ForEach-Object { if ($_ -match '[\s&|<>^()]') { '"' + $_ + '"' } else { $_ } }) -join ' ')
}

# Restituisce: FINITO, ANNULLATO oppure SCOLLEGATO
function Invoke-RobocopyProcess {
    param([string[]]$ArgList, [hashtable]$Sync, $Job, [long]$Base = 0, [long]$Massimo = 0, [long]$ScartoOrologio = 0)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = Join-Path $env:SystemRoot 'System32\robocopy.exe'
    $psi.Arguments = ConvertTo-RobocopyArgString $ArgList
    $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
    $proc = [System.Diagnostics.Process]::Start($psi)
    $Sync.CurrentProcess = $proc
    $esito = 'FINITO'; [long]$scritti = 0
    $fermoDa = [datetime]::UtcNow; $mancaDa = $null
    while (-not $proc.WaitForExit(150)) {
        if ($Sync.CancelRequested) { $esito = 'ANNULLATO'; try { $proc.Kill() } catch {}; break }
        $ora = [datetime]::UtcNow
        $Job.Finestre[-1] = ($Job.Finestre[-1] -split '\|')[0] + '|' + ($ora.Ticks + $ScartoOrologio)
        $w = [Trasf.Motore]::ByteScritti($proc)
        if ($w -gt $scritti) { $scritti = $w; $fermoDa = $ora; $mancaDa = $null }
        $Sync.TransferredBytes = $Base + [math]::Min($Massimo, $scritti)
        # Fermo da 5 secondi: il disco c'e' ancora? Gli si danno altri 10 secondi per tornare.
        if (($ora - $fermoDa).TotalSeconds -gt 5) {
            if ([Trasf.Motore]::EsisteCartella($Job.DestPath) -and [Trasf.Motore]::EsisteCartella($Job.SourcePath)) { $mancaDa = $null }
            elseif ($null -eq $mancaDa) { $mancaDa = $ora }
            elseif (($ora - $mancaDa).TotalSeconds -gt 10) { $esito = 'SCOLLEGATO'; try { $proc.Kill() } catch {}; break }
        }
    }
    $proc.WaitForExit()
    if ($Sync.CancelRequested) { $esito = 'ANNULLATO' }
    $codice = $proc.ExitCode
    $Sync.CurrentProcess = $null; $proc.Dispose()
    return [PSCustomObject]@{ Esito = $esito; ExitCode = $codice; Scritti = $scritti }
}

function Get-MotiviErrore {   # traduce i codici Windows trovati nel registro di robocopy
    param([string]$LogFile, [long]$DaByte = 0)
    $testi = @{ 5 = 'accesso negato'; 21 = 'disco non pronto'; 32 = 'file aperto da un altro programma'; 39 = 'disco pieno'; 53 = 'rete non trovata'
                64 = 'rete caduta'; 112 = 'spazio esaurito'; 1117 = 'errore del disco'; 23 = 'errore di lettura del disco'; 223 = 'file troppo grande per questo disco' }
    try {
        $fs = New-Object System.IO.FileStream($LogFile, 'Open', 'Read', 'ReadWrite')
        try { [void]$fs.Seek($DaByte, 'Begin'); $t = (New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::Unicode)).ReadToEnd() } finally { $fs.Dispose() }
        $cod = [regex]::Matches($t, '(?m)\b(?:ERRORE|ERROR)\b\D{0,5}(\d+)\s*\(0x') | ForEach-Object { [int]$_.Groups[1].Value } | Select-Object -Unique
        return (@($cod | ForEach-Object { if ($testi[$_]) { $testi[$_] } else { "errore Windows $_" } }) -join ', ')
    } catch { return '' }
}

function Split-Nomi {   # la riga di comando di Windows ha un limite: tanti file = piu' giri
    param([string[]]$Nomi, [int]$Limite = 12000)
    $giro = New-Object System.Collections.Generic.List[string]; $n = 0
    foreach ($x in $Nomi) {
        if ($giro.Count -and ($n + $x.Length + 3) -gt $Limite) { , $giro.ToArray(); $giro.Clear(); $n = 0 }
        $giro.Add($x); $n += $x.Length + 3
    }
    if ($giro.Count) { , $giro.ToArray() }
}

# ------------------------------------------------------------------ un elemento della coda, dall'inizio alla fine
# $Sync usa: CancelRequested, CurrentProcess, TransferredBytes, Prog (Avanzamento), InControllo, CurrentFileName
# Restituisce: Esito = OK | AVVISI | ERRORE | ANNULLATO | SCOLLEGATO
# Registro dei file illeggibili: sta accanto al programma, cosi' resta anche se si stacca il disco.
function Get-RegistroDanni { Join-Path $PSScriptRoot 'danneggiati.txt' }

function Invoke-CopiaFragile {
    param($Job, $Piano, [hashtable]$Sync, [long]$Base, [bool]$Sost, $Righe, [scriptblock]$Chiudi, [string]$ReportFile)
    $f = New-Object Trasf.Fragile($Piano, $Sost, [bool]$Job.Riprova, (Get-RegistroDanni), $Sync.Prog)
    $f.Avvia()
    while (-not $f.Finito) {
        Start-Sleep -Milliseconds 150
        if ($Sync.CancelRequested) { $Sync.Prog.Annulla = $true }
        $f.Controlla()
        $Sync.TransferredBytes = $Base + $f.Byte
        $q = [int]$f.FermoDa
        $Sync.CurrentFileName = "Disco danneggiato, leggo: $($Sync.Prog.Corrente)" + $(if ($q -ge 4) { "   (il disco non risponde da $q secondi, aspetta)" })
    }
    $rotti = @($Piano.Voci | Where-Object { $_.Rotto })
    $altri = @($Piano.Voci | Where-Object { -not $_.Rotto -and -not $_.Ok -and $_.Nota })
    $cartelle = @($Piano.Errori | Where-Object { $_ -like 'Cartella non leggibile*' }); $gravi = @($Piano.Errori | Where-Object { $_ -notlike 'Cartella non leggibile*' })
    $copiati = @($Piano.Voci | Where-Object { $_.Ok -and $_.Stato -ne 'Uguale' }).Count
    $uguali = $Piano.Conta('Uguale'); $diversi = if ($Sost) { 0 } else { $Piano.Conta('Diverso') }
    foreach ($v in $rotti) { $Righe.Add("   ILLEGGIBILE  $($v.Rel): $($v.Nota)") }
    foreach ($v in $altri) { $Righe.Add("   NO  $($v.Rel): $($v.Nota)") }
    foreach ($e in $Piano.Errori) { $Righe.Add("   NO  $e") }
    if ($diversi) { foreach ($v in ($Piano.Voci | Where-Object { $_.Stato -eq 'Diverso' } | Select-Object -First 500)) { $Righe.Add("   LASCIATO  $($v.Rel): di là c'era già un file diverso") } }
    if ($Piano.FileEsclusi + $Piano.CartelleEscluse) { $Righe.Add("   ESCLUSI come richiesto ($($Job.Escludi -join '; ')): $($Piano.FileEsclusi) file e $($Piano.CartelleEscluse) cartelle.") }
    if ($Piano.Collegamenti) { $Righe.Add("   Nota: $($Piano.Collegamenti) collegamenti non sono stati seguiti.") }
    $dove = ''
    if ($rotti.Count + $cartelle.Count) {
        $el = Join-Path (Split-Path $ReportFile) ((Split-Path $ReportFile -Leaf) -replace '^resoconto', 'file_da_recuperare')
        if ($el -eq $ReportFile) { $el = "$ReportFile.da_recuperare.txt" }
        $r = @("Da recuperare, dal disco danneggiato: $($Job.SourcePath)", '') + @($rotti | ForEach-Object { "$($_.Rel)    ($(Format-Size $_.Len), $($_.Nota))" }) + @($cartelle | ForEach-Object { "$_  - non so quali file contenga" }) + ''
        try { [System.IO.File]::AppendAllText($el, (($r -join "`r`n") + "`r`n"), (New-Object System.Text.UTF8Encoding $true)); $dove = " Elenco: $(Split-Path $el -Leaf)." } catch {}
    }
    $pezzi = "$copiati copiati" + $(if ($uguali) { ", $uguali già presenti" }) + $(if ($rotti.Count) { ", $($rotti.Count) $(if ($rotti.Count -eq 1) { 'illeggibile' } else { 'illeggibili' })" }) + $(if ($cartelle.Count) { ", cartelle illeggibili: $($cartelle.Count)" })
    switch ($f.Esito) {
        'ANNULLATO'  { return (& $Chiudi 'ANNULLATO' 'Interrotto' "interrotto: $pezzi. Premi AVVIA CODA per riprendere.$dove") }
        'SCOLLEGATO' { return (& $Chiudi 'SCOLLEGATO' 'Interrotto: scollegato' "un disco non risponde più: $pezzi. Ricollega e premi AVVIA CODA: i file illeggibili verranno saltati.$dove") }
        'BLOCCATO'   { return (& $Chiudi 'SCOLLEGATO' 'Interrotto: disco bloccato' "il disco si è bloccato: $pezzi. Stacca il disco danneggiato, ricollegalo e premi AVVIA CODA: quel file verrà saltato.$dove") }
        'PIENO'      { return (& $Chiudi 'ERRORE' 'Errore: spazio' "la destinazione è piena: $pezzi.$dove") }
        'ERRORE'     { return (& $Chiudi 'ERRORE' 'Errore' "errore: $($f.Messaggio) ($pezzi).$dove") }
    }
    $Sync.TransferredBytes = $Base + $f.Byte
    $n = $altri.Count + $gravi.Count
    if ($n) { return (& $Chiudi 'ERRORE' "Errore: $n file" "$pezzi, $n con altri problemi.$dove") }
    if ($rotti.Count + $cartelle.Count) { return (& $Chiudi 'AVVISI' "Completato, illeggibili: $($rotti.Count + $cartelle.Count)" "$pezzi.$dove") }
    if ($diversi) { return (& $Chiudi 'AVVISI' "Completato, $diversi lasciati" "$pezzi. $diversi file NON copiati perché di là ce n'è già uno diverso con lo stesso nome.") }
    return (& $Chiudi 'OK' 'Completato' "$pezzi.")
}

function Invoke-Trasferimento {
    param([Parameter(Mandatory)]$Job, [Parameter(Mandatory)]$Piano, [Parameter(Mandatory)][hashtable]$Sync,
          [long]$Base = 0, [Parameter(Mandatory)][string]$LogFile, [Parameter(Mandatory)][string]$ReportFile)

    $righe = New-Object System.Collections.Generic.List[string]
    $sost = ($Job.Conflitti -eq 'SOSTITUISCI'); $sposta = ($Job.OpMode -eq 'MOVE')
    $nuovi = $Piano.Conta('Nuovo'); $uguali = $Piano.Conta('Uguale'); $diversi = $Piano.Conta('Diverso')
    [long]$daCopiare = $Piano.Peso('Nuovo') + $(if ($sost) { $Piano.Peso('Diverso') } else { 0 })
    $righe.Add("$($Job.AzioneLabel): $($Job.OrigineLabel)"); $righe.Add("   verso: $($Job.DestPath)")

    $chiudi = {
        param([string]$Esito, [string]$Stato, [string]$Testo)
        $righe.Add("   ESITO: $Testo"); $righe.Add('')
        try { [System.IO.File]::AppendAllText($ReportFile, (($righe -join "`r`n") + "`r`n"), (New-Object System.Text.UTF8Encoding $true)) } catch {}
        $Job.Stato = $Stato
        [PSCustomObject]@{ Esito = $Esito; Testo = $Testo }
    }
    $interrotto = {
        param([string]$Perche)
        $n = [Trasf.Motore]::PulisciParziali($Piano, [string[]]$Job.Finestre)
        if ($n) { $righe.Add("   Tolti $n file rimasti a metà nella destinazione.") }
        if ($Perche -eq 'ANNULLATO') { & $chiudi 'ANNULLATO' 'Interrotto' 'interrotto. Premi AVVIA CODA per riprendere.' }
        else { & $chiudi 'SCOLLEGATO' 'Interrotto: scollegato' 'un disco o la rete non risponde più. Ricollega e premi AVVIA CODA: riprende da dove era.' }
    }

    if ($sposta -and $Job.SpeedMode -eq 'DAMAGED') { return (& $chiudi 'ERRORE' 'Errore: solo COPIA' 'da un disco danneggiato si può solo COPIARE. Non è stato toccato niente.') }
    $Job.Stato = 'In corso...'; $Sync.CurrentFileName = "Copia: $($Job.OrigineLabel)"
    try {
        if (-not [Trasf.Motore]::EsisteCartella($Job.SourcePath)) { return (& $chiudi 'SCOLLEGATO' 'Interrotto: scollegato' 'l''origine non è raggiungibile. Non è stato toccato niente.') }
        if ($null -eq [Trasf.Motore]::Esistente($Job.DestPath)) { return (& $chiudi 'SCOLLEGATO' 'Interrotto: scollegato' 'la destinazione non è raggiungibile. Non è stato toccato niente.') }
        $sp = [Trasf.Motore]::Spazio($Job.DestPath)
        if ($sp -and $Piano.SpazioServe($sp[2], $sost) -gt $sp[0]) { return (& $chiudi 'ERRORE' 'Errore: spazio' 'spazio insufficiente nella destinazione. Non è stato copiato niente.') }
        [void][System.IO.Directory]::CreateDirectory([Trasf.Motore]::L($Job.DestPath))

        # File di prova: dice se si può scrivere, che ora segna il disco di arrivo e se
        # origine e destinazione sono in realtà lo stesso posto visto con due nomi diversi.
        $prova = '~prova_' + [guid]::NewGuid().ToString('N') + '.tmp'
        $pf = [Trasf.Motore]::L($Job.DestPath.TrimEnd('\') + '\' + $prova)
        [System.IO.File]::WriteAllText($pf, 'prova')
        try {
            $scarto = ([System.IO.File]::GetLastWriteTimeUtc($pf) - [datetime]::UtcNow).Ticks
            $stesso = [System.IO.File]::Exists([Trasf.Motore]::L($Job.SourcePath.TrimEnd('\') + '\' + $prova))
        } finally { [System.IO.File]::Delete($pf) }
        if ($stesso) { return (& $chiudi 'ERRORE' 'Errore: stessa cartella' 'origine e destinazione sono la stessa cartella vista con due nomi. Non è stato toccato niente.') }

        if (@($Job.Finestre).Count) { [void][Trasf.Motore]::PulisciParziali($Piano, [string[]]$Job.Finestre) }
        if ($Job.SpeedMode -eq 'DAMAGED') { return (Invoke-CopiaFragile -Job $Job -Piano $Piano -Sync $Sync -Base $Base -Sost $sost -Righe $righe -Chiudi $chiudi -ReportFile $ReportFile) }

        $t = [datetime]::UtcNow.Ticks + $scarto
        $Job.Finestre = @($Job.Finestre) + "$t|$t"
        # La finestra mette al sicuro sul disco questo orario PRIMA che robocopy parta: cosi' anche
        # dopo un blackout un file a meta' si riconosce come nostro.
        $Sync.ChiediSalva = $true
        for ($k = 0; $k -lt 100 -and $Sync.ChiediSalva -and $Sync.ConFinestra; $k++) { Start-Sleep -Milliseconds 50 }

        # --- copia
        $codice = 0; $logDa = if (Test-Path -LiteralPath $LogFile) { (Get-Item -LiteralPath $LogFile).Length } else { 0 }
        $giri = New-Object object[] 1   # una cartella = un giro solo, senza elenco di nomi
        if ($Job.Kind -eq 'Files') { $giri = @(Split-Nomi @($Piano.Voci | Where-Object { $_.Stato -ne 'Uguale' -and ($sost -or $_.Stato -ne 'Diverso') } | ForEach-Object Rel)) }
        [long]$fatti = 0
        foreach ($g in $giri) {
            $r = Invoke-RobocopyProcess -ArgList (Build-RobocopyArgs -Job $Job -Nomi $g -LogFile $LogFile -Piano $Piano) -Sync $Sync -Job $Job `
                -Base ($Base + $fatti) -Massimo ($daCopiare - $fatti) -ScartoOrologio $scarto
            if ($r.Esito -ne 'FINITO') { return (& $interrotto $r.Esito) }
            $fatti = [math]::Min($daCopiare, $fatti + $r.Scritti); $codice = $codice -bor $r.ExitCode
        }
        if (-not [Trasf.Motore]::EsisteCartella($Job.DestPath) -or -not [Trasf.Motore]::EsisteCartella($Job.SourcePath)) { return (& $interrotto 'SCOLLEGATO') }
        if ($Job.Kind -eq 'Folder' -and (Test-IsRadice $Job.SourcePath) -and -not (Test-IsRadice $Job.DestPath)) {
            # la radice di un disco e' "nascosta di sistema" e robocopy passa l'attributo alla copia
            $di = New-Object System.IO.DirectoryInfo([Trasf.Motore]::L($Job.DestPath)); $di.Attributes = 'Directory'
        }
        $Sync.TransferredBytes = $Base + $daCopiare

        # --- controllo
        $Job.Stato = 'Controllo...'; $Sync.Prog.Azzera(); $Sync.InControllo = $true
        try { $male = [Trasf.Motore]::Verifica($Piano, $sost, [bool]$Job.Completo, $Sync.Prog) } finally { $Sync.InControllo = $false }
        if ($Sync.CancelRequested) { return (& $interrotto 'ANNULLATO') }
        $pezzi = "$nuovi copiati" + $(if ($sost -and $diversi) { ", $diversi sostituiti" }) + $(if ($uguali) { ", $uguali già presenti" })
        $guai = @($Piano.Voci | Where-Object { -not $_.Ok -and $_.Nota -and ($sost -or $_.Stato -ne 'Diverso') })
        if ($male -or $Piano.Errori.Count) {
            foreach ($g in ($guai | Select-Object -First 500)) { $righe.Add("   NO  $($g.Rel): $($g.Nota)") }
            foreach ($e in $Piano.Errori) { $righe.Add("   NO  $e") }
            $perche = Get-MotiviErrore -LogFile $LogFile -DaByte $logDa
            $n = $male + $Piano.Errori.Count
            # avanzi di file non riusciti: via, cosi' non sembrano buoni
            [void][Trasf.Motore]::PulisciParziali($Piano, [string[]]$Job.Finestre)
            return (& $chiudi 'ERRORE' "Errore: $n file" ($(if ($n -eq 1) { "1 problema" } else { "$n problemi" }) + $(if ($perche) { " ($perche)" }) + $(if ($sposta) { '. Gli originali sono TUTTI ancora al loro posto.' } else { '.' })))
        }
        if ($codice -ge 8) { $righe.Add("   Nota: robocopy ha segnalato un avviso (codice $codice), ma tutti i file previsti risultano a posto.") }

        # --- spostamento: ora, e solo ora, si tolgono gli originali
        $nonTolti = New-Object System.Collections.Generic.List[string]
        if ($sposta) {
            $Job.Stato = 'Tolgo originali...'; $Sync.CurrentFileName = "Controllo riuscito, tolgo gli originali: $($Job.OrigineLabel)"
            $tolti = [Trasf.Motore]::TogliOriginali($Piano, $Sync.Prog, $nonTolti)
            $pezzi += ", $tolti originali tolti"
            foreach ($x in $nonTolti) { $righe.Add("   RIMASTO  $x") }
            if ($Sync.CancelRequested) { return (& $chiudi 'ANNULLATO' 'Interrotto' 'interrotto mentre toglievo gli originali: le copie ci sono già tutte. Premi AVVIA CODA per finire.') }
        }
        if ($Job.Kind -eq 'Folder' -and $null -ne [Trasf.Motore]::PosizioneProgramma($Job.SourcePath)) { $righe.Add('   Nota: la coda e i resoconti di Trasferisci Ovunque non sono stati copiati, perché sono in uso.') }
        if ($Piano.FileEsclusi + $Piano.CartelleEscluse) { $righe.Add("   ESCLUSI come richiesto ($($Job.Escludi -join '; ')): $($Piano.FileEsclusi) file e $($Piano.CartelleEscluse) cartelle, rimasti solo nell'origine.") }
        if ($Piano.Collegamenti) { $righe.Add("   Nota: $($Piano.Collegamenti) collegamenti (cartelle o file che puntano altrove) non sono stati seguiti.") }
        if ($diversi -and -not $sost) {
            foreach ($v in ($Piano.Voci | Where-Object { $_.Stato -eq 'Diverso' } | Select-Object -First 500)) { $righe.Add("   LASCIATO  $($v.Rel): di là c'era già un file diverso") }
            return (& $chiudi 'AVVISI' "Completato, $diversi lasciati" "$pezzi. $diversi file NON copiati perché di là ce n'è già uno diverso con lo stesso nome.")
        }
        if ($nonTolti.Count) { return (& $chiudi 'AVVISI' "Completato, $($nonTolti.Count) rimasti" "$pezzi. $($nonTolti.Count) originali non si sono lasciati togliere (la copia c'è).") }
        return (& $chiudi 'OK' 'Completato' "$pezzi.")
    }
    catch {
        $msg = $_.Exception.Message
        try { if ($Sync.CurrentProcess -and -not $Sync.CurrentProcess.HasExited) { $Sync.CurrentProcess.Kill() } } catch {}
        $Sync.CurrentProcess = $null; $Sync.InControllo = $false
        return (& $chiudi 'ERRORE' 'Errore' "errore: $msg$(if ($sposta) { ' Gli originali non controllati non sono stati tolti.' })")
    }
}
