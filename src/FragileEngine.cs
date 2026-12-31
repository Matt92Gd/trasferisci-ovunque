using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace TrasferisciOvunque
{
    /// <summary>
    /// Motore dedicato per salvare file da dischi danneggiati.
    /// Solo COPIA, un file alla volta, senza insistere sui settori illeggibili.
    /// Compatibile al 100% con il formato danneggiati.txt della v1.
    /// </summary>
    public sealed class FragileEngine
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string f, uint acc, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle h, IntPtr b, int n, out int letti, IntPtr o);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenThread(uint acc, bool inh, uint id);

        [DllImport("kernel32.dll")]
        private static extern bool CancelSynchronousIo(IntPtr h);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr h);

        public static int Attesa = 30;
        public static int AttesaAnnullo = 15;
        public static int LentezzaMax = 120;
        public static Dictionary<string, int> Guasti = null; // solo per prove automatiche

        private const int ChunkSize = 262144;

        private readonly TransferPlan _plan;
        private readonly bool _overwrite;
        private readonly bool _retryDamaged;
        private readonly string _registryPath;
        private readonly ProgressTracker _prog;
        private readonly ManualResetEventSlim _pauseGate;
        private readonly Action<PlanEntry, long, string, string> _onFileUpdate;

        private readonly object _lock = new object();
        private Dictionary<string, string> _broken;
        private StreamWriter _reg;
        private FileStream _regFs;
        private string _diskSig;
        private string _baseRel;
        private volatile bool _reading;
        private volatile bool _timedOut;
        private volatile bool _abandoned;
        private volatile bool _cancelIo;
        private long _heartbeat;
        private uint _threadId;
        private PlanEntry _current;
        private long _bytesDone;

        public volatile bool Finished;
        public volatile string Outcome = ""; // FINITO, ANNULLATO, SCOLLEGATO, BLOCCATO, PIENO, ERRORE
        public volatile string Message = "";

        public long BytesDone { get { return Interlocked.Read(ref _bytesDone); } }
        public double StalledSeconds { get { return (DateTime.UtcNow.Ticks - Interlocked.Read(ref _heartbeat)) / 1e7; } }

        public FragileEngine(
            TransferPlan plan,
            bool overwrite,
            bool retryDamaged,
            string registryPath,
            ProgressTracker prog,
            ManualResetEventSlim pauseGate,
            Action<PlanEntry, long, string, string> onFileUpdate)
        {
            _plan = plan;
            _overwrite = overwrite;
            _retryDamaged = retryDamaged;
            _registryPath = registryPath;
            _prog = prog;
            _pauseGate = pauseGate;
            _onFileUpdate = onFileUpdate;
        }

        private static void IdentifyDisk(string src, out string sig, out string rel)
        {
            string real = NativeStorage.RealPath(src).TrimEnd('\\');
            string vol = NativeStorage.VolumeOf(src);
            uint s = NativeStorage.SerialOf(src);
            sig = s == 0 ? "" : s.ToString("X8");
            rel = s != 0 && (real + "\\").StartsWith(vol, StringComparison.OrdinalIgnoreCase)
                ? (real + "\\").Substring(vol.Length).TrimEnd('\\')
                : real;
        }

        private static string KeyFor(string sig, string rel, PlanEntry v)
        {
            return (sig + "|" + (rel.Length == 0 ? "" : rel + "\\") + v.Rel + "|" + v.Len + "|" + v.Mt.Ticks).ToLowerInvariant();
        }

        private static Dictionary<string, string> ReadRegistry(string path)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            string open = null;
            if (!File.Exists(path)) return map;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                string[] q = line.Replace("\0", "").Split('\t');
                if (q.Length < 2) continue;
                if (q[0] == "LEGGO") open = q[1];
                else if (q[0] == "CHIUSO") { if (open == q[1]) open = null; }
                else if (q[0] == "BUONO") { map.Remove(q[1]); if (open == q[1]) open = null; }
                else if (q[0] == "ROTTO" && q.Length > 2) { map[q[1]] = q[2]; if (open == q[1]) open = null; }
            }
            if (open != null) map[open] = "il PC si è spento o bloccato mentre lo leggevo";
            return map;
        }

        public static int CountAlreadyMarked(TransferPlan plan, string registryPath)
        {
            Dictionary<string, string> map = ReadRegistry(registryPath);
            if (map.Count == 0) return 0;
            string sig, rel;
            IdentifyDisk(plan.Src, out sig, out rel);
            int n = 0;
            for (int i = 0; i < plan.Voci.Count; i++)
            {
                PlanEntry v = plan.Voci[i];
                if (v.Stato != FileState.Uguale && map.ContainsKey(KeyFor(sig, rel, v))) n++;
            }
            return n;
        }

        private void WriteReg(string kind, PlanEntry v, string reason, bool flushDisk)
        {
            lock (_lock)
            {
                if (_reg == null) return;
                string clean = (reason ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
                _reg.Write(kind + "\t" + KeyFor(_diskSig, _baseRel, v) + "\t" + clean + "\r\n");
                _reg.Flush();
                if (flushDisk) _regFs.Flush(true);
            }
        }

        private void MarkBroken(PlanEntry v, string reason)
        {
            v.Rotto = true;
            v.Nota = reason;
            WriteReg("ROTTO", v, reason, true);
            Notify(v, 0, "Illeggibile", reason);
        }

        private void CloseReg()
        {
            lock (_lock)
            {
                if (_reg != null)
                {
                    try { _reg.Dispose(); } catch { }
                    _reg = null;
                }
            }
        }

        private void Notify(PlanEntry v, long copied, string status, string note)
        {
            if (_onFileUpdate != null) _onFileUpdate(v, copied, status, note);
        }

        public void Start()
        {
            IdentifyDisk(_plan.Src, out _diskSig, out _baseRel);
            _broken = ReadRegistry(_registryPath);
            string dir = Path.GetDirectoryName(_registryPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in _broken)
                sb.Append("ROTTO\t").Append(kv.Key).Append('\t').Append(kv.Value).Append("\r\n");

            string tmp = _registryPath + ".tmp";
            using (FileStream fs = new FileStream(tmp, FileMode.Create))
            {
                byte[] b = Encoding.UTF8.GetBytes(sb.ToString());
                fs.Write(b, 0, b.Length);
                fs.Flush(true);
            }
            if (!NativeStorage.MoveFileExW(NativeStorage.LongPath(tmp), NativeStorage.LongPath(_registryPath), 9))
                throw new IOException("Non riesco a scrivere " + _registryPath);

            _regFs = new FileStream(_registryPath, FileMode.Append, FileAccess.Write, FileShare.Read);
            _reg = new StreamWriter(_regFs, new UTF8Encoding(false));
            Beat(false);

            Thread th = new Thread(Work);
            th.IsBackground = true;
            th.Start();
        }

        private void Beat(bool reading)
        {
            Interlocked.Exchange(ref _heartbeat, DateTime.UtcNow.Ticks);
            _reading = reading;
        }

        private void CancelIo()
        {
            _cancelIo = true;
            if (_threadId == 0) return;
            IntPtr h = OpenThread(1, false, _threadId);
            if (h != IntPtr.Zero) { CancelSynchronousIo(h); CloseHandle(h); }
        }

        private void Abandon(string outcome)
        {
            _abandoned = true;
            Outcome = outcome;
            CloseReg();
            Finished = true;
        }

        public void CheckWatchdog()
        {
            if (Finished) return;
            if (_pauseGate != null && !_pauseGate.IsSet) { Beat(false); return; }
            double s = StalledSeconds;
            PlanEntry v = _current;
            if (_prog.Annulla)
            {
                if (s > 2) CancelIo();
                if (s > 10)
                {
                    if (_reading && v != null) MarkBroken(v, "il disco si è bloccato mentre lo leggevo");
                    Abandon("ANNULLATO");
                }
                return;
            }
            int max = _reading ? Attesa : Math.Max(Attesa, 60);
            if (s <= max) return;
            _timedOut = true;
            CancelIo();
            if (s <= max + AttesaAnnullo) return;
            if (_reading && v != null)
            {
                MarkBroken(v, "il disco si è bloccato mentre lo leggevo");
                Abandon("BLOCCATO");
            }
            else
            {
                Abandon("SCOLLEGATO");
            }
        }

        private static bool IsDiskError(int e)
        {
            return e == 23 || e == 25 || e == 27 || e == 30 || e == 483 || e == 1117 || e == 1392 || e == 1393;
        }

        private static string ErrorText(int e)
        {
            if (e == 23) return "dati illeggibili (settore rovinato)";
            if (e == 1117 || e == 483) return "errore del disco (" + e + ")";
            return new Win32Exception(e).Message.Trim() + " (" + e + ")";
        }

        private void Work()
        {
            _threadId = GetCurrentThreadId();
            IntPtr raw = Marshal.AllocHGlobal(ChunkSize + 4096);
            IntPtr buf = new IntPtr((raw.ToInt64() + 4095) / 4096 * 4096);
            byte[] bytes = new byte[ChunkSize];
            string outcome = "FINITO";

            try
            {
                for (int i = 0; i < _plan.Cartelle.Count; i++)
                {
                    Beat(false);
                    DirectoryInfo d = Directory.CreateDirectory(NativeStorage.LongPath(NativeStorage.CombinePath(_plan.Dst, _plan.Cartelle[i])));
                    foreach (FileInfo f in d.GetFiles("~trasf_*.~incompleto"))
                    {
                        try { f.Attributes = FileAttributes.Normal; f.Delete(); } catch { }
                    }
                }

                for (int i = 0; i < _plan.Voci.Count; i++)
                {
                    PlanEntry v = _plan.Voci[i];
                    if (_abandoned) return;
                    if (_pauseGate != null)
                    {
                        while (!_pauseGate.IsSet && !_prog.Annulla) { Beat(false); Thread.Sleep(120); }
                    }
                    if (_prog.Annulla) { outcome = "ANNULLATO"; break; }
                    if (v.Stato == FileState.Uguale) { v.Ok = true; Notify(v, v.Len, "Già presente", ""); continue; }
                    if (v.Stato == FileState.Diverso && !_overwrite) { Notify(v, 0, "Saltato", "Esiste già un file diverso"); continue; }

                    long before = BytesDone;
                    string reason;
                    if (!_retryDamaged && _broken.TryGetValue(KeyFor(_diskSig, _baseRel, v), out reason))
                    {
                        v.Rotto = true;
                        v.Nota = "saltato, già segnato: " + reason;
                        Notify(v, 0, "Illeggibile", v.Nota);
                    }
                    else
                    {
                        _prog.Corrente = v.Rel;
                        _timedOut = false;
                        _cancelIo = false;
                        _current = v;
                        Notify(v, 0, "In copia", "");
                        outcome = CopyOne(v, buf, bytes);
                        _current = null;
                        if (_abandoned) return;
                        if (outcome != "FINITO") break;
                    }

                    Interlocked.Exchange(ref _bytesDone, before + v.Len);
                    _prog.File++;
                }

                if (outcome == "FINITO")
                {
                    for (int i = 0; i < _plan.Cartelle.Count; i++)
                    {
                        try
                        {
                            Beat(false);
                            DirectoryInfo s = new DirectoryInfo(NativeStorage.LongPath(NativeStorage.CombinePath(_plan.Src, _plan.Cartelle[i])));
                            DirectoryInfo d = new DirectoryInfo(NativeStorage.LongPath(NativeStorage.CombinePath(_plan.Dst, _plan.Cartelle[i])));
                            d.CreationTimeUtc = s.CreationTimeUtc;
                            d.LastWriteTimeUtc = s.LastWriteTimeUtc;
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                if (_abandoned) return;
                Message = ex.Message;
                outcome = NativeStorage.DirectoryExists(_plan.Dst) ? "ERRORE" : "SCOLLEGATO";
            }
            finally
            {
                Marshal.FreeHGlobal(raw);
            }

            if (_abandoned) return;
            CloseReg();
            Outcome = outcome;
            Finished = true;
        }

        private string CopyOne(PlanEntry v, IntPtr buf, byte[] bytes)
        {
            string s = NativeStorage.LongPath(NativeStorage.CombinePath(_plan.Src, v.Rel));
            string d = NativeStorage.LongPath(NativeStorage.CombinePath(_plan.Dst, v.Rel));
            string tmp = d.Substring(0, d.LastIndexOf('\\') + 1) + "~trasf_" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".~incompleto";
            WriteReg("LEGGO", v, "", true);

            int err = 0;
            double dur = 0;
            double slow = 0;
            long total = 0;
            string otherErr = null;
            bool complete = false;
            FileAttributes att = FileAttributes.Normal;
            DateTime created = v.Mt;
            string hex = "";

            try
            {
                Beat(true);
                DateTime t0 = DateTime.UtcNow;
                using (SafeFileHandle h = CreateFileW(s, 0x80000000, 1, IntPtr.Zero, 3, 0x28000000, IntPtr.Zero))
                {
                    if (h.IsInvalid)
                    {
                        err = Marshal.GetLastWin32Error();
                        dur = (DateTime.UtcNow - t0).TotalSeconds;
                    }
                    else
                    {
                        FileInfo fi = new FileInfo(s);
                        att = fi.Attributes;
                        created = fi.CreationTimeUtc;
                        if (fi.Length != v.Len || fi.LastWriteTimeUtc != v.Mt)
                        {
                            otherErr = "l'originale è cambiato durante la copia";
                        }
                        else
                        {
                            Beat(false);
                            using (IStreamingHasher hasher = new Xxh64Hasher())
                            using (FileStream o = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096))
                            {
                                while (total < v.Len)
                                {
                                    if (_abandoned || _prog.Annulla) break;
                                    if (_pauseGate != null)
                                    {
                                        while (!_pauseGate.IsSet && !_prog.Annulla) { Beat(false); Thread.Sleep(120); }
                                        if (_prog.Annulla) break;
                                    }
                                    int n;
                                    Beat(true);
                                    t0 = DateTime.UtcNow;
                                    err = ReadChunk(h, v, total, buf, out n);
                                    dur = (DateTime.UtcNow - t0).TotalSeconds;
                                    if (_abandoned || err != 0) break;
                                    if (n == 0) { otherErr = "il file è più corto del previsto"; break; }
                                    if (dur > 3)
                                    {
                                        slow += dur;
                                        if (slow > LentezzaMax) { _timedOut = true; err = 121; break; }
                                    }
                                    Beat(false);
                                    Marshal.Copy(buf, bytes, 0, n);
                                    hasher.Update(bytes, 0, n);
                                    o.Write(bytes, 0, n);
                                    total += n;
                                    Interlocked.Add(ref _bytesDone, n);
                                    Notify(v, total, "In copia", "");
                                }
                                if (total == v.Len && err == 0 && otherErr == null)
                                {
                                    Beat(false);
                                    o.Flush(true);
                                    hex = hasher.FinalizeHex();
                                    complete = true;
                                }
                            }
                        }
                    }
                }

                if (_abandoned) { TryDelete(tmp); return "FINITO"; }
                if (complete)
                {
                    Beat(false);
                    File.SetCreationTimeUtc(tmp, created);
                    File.SetLastWriteTimeUtc(tmp, v.Mt);
                    if (_overwrite && File.Exists(d)) File.SetAttributes(d, FileAttributes.Normal);
                    if (!NativeStorage.MoveFileExW(tmp, d, _overwrite ? 9u : 8u))
                    {
                        int e = Marshal.GetLastWin32Error();
                        TryDelete(tmp);
                        WriteReg("CHIUSO", v, "", false);
                        if (!NativeStorage.DirectoryExists(_plan.Dst)) return "SCOLLEGATO";
                        v.Nota = "non riesco a dargli il nome definitivo: " + ErrorText(e);
                        Notify(v, 0, "Errore", v.Nota);
                        return "FINITO";
                    }
                    FileAttributes keep = att & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive);
                    try { File.SetAttributes(d, keep == 0 ? FileAttributes.Normal : keep); } catch { }
                    v.Ok = new FileInfo(d).Length == v.Len;
                    v.Checksum = hex;
                    if (!v.Ok) v.Nota = "copia con dimensione diversa";
                    WriteReg(v.Ok ? "BUONO" : "CHIUSO", v, "", false);
                    Notify(v, v.Len, v.Ok ? "Copiato" : "Errore", v.Nota ?? "");
                    return "FINITO";
                }
            }
            catch (Exception ex)
            {
                if (_abandoned) return "FINITO";
                int e = Marshal.GetHRForException(ex) & 0xFFFF;
                TryDelete(tmp);
                WriteReg("CHIUSO", v, "", false);
                if (_prog.Annulla) return "ANNULLATO";
                if (e == 112 || e == 39) return "PIENO";
                if (!NativeStorage.DirectoryExists(_plan.Dst) || !NativeStorage.DirectoryExists(_plan.Src)) return "SCOLLEGATO";
                v.Nota = ex.Message;
                Notify(v, 0, "Errore", v.Nota);
                return "FINITO";
            }

            TryDelete(tmp);
            if (_prog.Annulla)
            {
                if (err != 0 && dur > 5) MarkBroken(v, "il disco si è bloccato mentre lo leggevo");
                else WriteReg("CHIUSO", v, "", false);
                return "ANNULLATO";
            }
            if (_timedOut)
            {
                MarkBroken(v, err == 121 ? "lettura lentissima, probabile zona rovinata" : "il disco non rispondeva mentre lo leggevo");
                return NativeStorage.DirectoryExists(_plan.Src) ? "FINITO" : "SCOLLEGATO";
            }
            if (err != 0)
            {
                if (IsDiskError(err)) MarkBroken(v, ErrorText(err));
                Beat(true);
                if (!NativeStorage.DirectoryExists(_plan.Src))
                {
                    if (!v.Rotto)
                    {
                        if (dur > 5) MarkBroken(v, "il disco si è bloccato mentre lo leggevo");
                        else WriteReg("CHIUSO", v, "", false);
                    }
                    return "SCOLLEGATO";
                }
                if (!v.Rotto)
                {
                    v.Nota = ErrorText(err);
                    WriteReg("CHIUSO", v, "", false);
                    Notify(v, 0, "Errore", v.Nota);
                }
                return "FINITO";
            }
            v.Nota = otherErr;
            WriteReg("CHIUSO", v, "", false);
            Notify(v, 0, "Errore", v.Nota ?? "");
            return "FINITO";
        }

        private static void TryDelete(string f)
        {
            try { if (File.Exists(f)) File.Delete(f); } catch { }
        }

        private int ReadChunk(SafeFileHandle h, PlanEntry v, long offset, IntPtr buf, out int n)
        {
            n = 0;
            int fault;
            if (Guasti != null && offset >= v.Len / 2 && Guasti.TryGetValue(v.Rel, out fault))
            {
                if (fault > 0) return fault;
                if (fault == -1) { while (!_cancelIo) Thread.Sleep(20); return 995; }
                Thread.Sleep(600000);
                return 995;
            }
            return ReadFile(h, buf, ChunkSize, out n, IntPtr.Zero) ? 0 : Marshal.GetLastWin32Error();
        }
    }
}
