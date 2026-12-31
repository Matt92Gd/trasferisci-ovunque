using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TrasferisciOvunque
{
    public static class NativeStorage
    {
        public const string Versione = "2.0.0";
        public static string ProgramDir = AppDomain.CurrentDomain.BaseDirectory;

        [StructLayout(LayoutKind.Sequential)]
        private struct INFO_FILE
        {
            public uint Attr;
            public uint c1, c2, a1, a2, w1, w2;
            public uint Serial, SizeHigh, SizeLow, Links, IdxHigh, IdxLow;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetDiskFreeSpaceExW(string d, out ulong avail, out ulong tot, out ulong free);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetDiskFreeSpaceW(string d, out uint sec, out uint bytes, out uint fc, out uint tc);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetVolumePathNameW(string f, StringBuilder v, uint n);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetVolumeInformationW(string r, StringBuilder n, uint nl, out uint ser, out uint mc, out uint fl, StringBuilder fs, uint fsl);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFileW(string f, uint acc, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(IntPtr h, out INFO_FILE i);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint GetFinalPathNameByHandleW(IntPtr h, StringBuilder s, uint n, uint fl);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool MoveFileExW(string a, string b, uint f);

        [DllImport("kernel32.dll")]
        public static extern uint SetThreadExecutionState(uint f);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private static readonly TimeSpan TimeTolerance = TimeSpan.FromSeconds(2);
        private static readonly IntPtr NoHandle = new IntPtr(-1);

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int val = 1;
            try
            {
                // DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 20H1+ / Windows 11)
                if (DwmSetWindowAttribute(hwnd, 20, ref val, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref val, sizeof(int));
            }
            catch { }
        }

        public static void SetKeepAwake(bool enable)
        {
            try { SetThreadExecutionState(enable ? 0x80000001u : 0x80000000u); } catch { }
        }

        public static string LongPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            if (p.StartsWith(@"\\?\")) return p;
            return p.StartsWith(@"\\") ? @"\\?\UNC\" + p.Substring(2) : @"\\?\" + p;
        }

        public static string CombinePath(string a, string rel)
        {
            if (string.IsNullOrEmpty(rel)) return a;
            return a.TrimEnd('\\') + "\\" + rel;
        }

        public static bool DateMatches(DateTime a, DateTime b)
        {
            return (a - b).Duration() <= TimeTolerance;
        }

        public static bool DirectoryExists(string p)
        {
            return !string.IsNullOrEmpty(p) && Directory.Exists(LongPath(p));
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 0) return "da contare";
            const double KB = 1024.0;
            const double MB = KB * 1024.0;
            const double GB = MB * 1024.0;
            const double TB = GB * 1024.0;
            if (bytes >= TB) return string.Format("{0:N2} TB", bytes / TB);
            if (bytes >= GB) return string.Format("{0:N2} GB", bytes / GB);
            if (bytes >= MB) return string.Format("{0:N1} MB", bytes / MB);
            if (bytes >= KB) return string.Format("{0:N1} KB", bytes / KB);
            return bytes + " B";
        }

        public static string FormatSpeed(double bytesPerSec)
        {
            if (bytesPerSec <= 0.1) return "—";
            const double KB = 1024.0;
            const double MB = KB * 1024.0;
            const double GB = MB * 1024.0;
            if (bytesPerSec >= GB) return string.Format("{0:N2} GB/s", bytesPerSec / GB);
            if (bytesPerSec >= MB) return string.Format("{0:N1} MB/s", bytesPerSec / MB);
            if (bytesPerSec >= KB) return string.Format("{0:N0} KB/s", bytesPerSec / KB);
            return string.Format("{0:N0} B/s", bytesPerSec);
        }

        public static string FormatEta(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) return "—";
            if (seconds < 1) return "< 1 s";
            if (seconds < 60) return string.Format("{0:0} s", Math.Ceiling(seconds));
            TimeSpan ts = TimeSpan.FromSeconds(Math.Ceiling(seconds));
            if (ts.TotalHours >= 1) return string.Format("{0}h {1}m", (int)ts.TotalHours, ts.Minutes);
            return string.Format("{0}m {1:00}s", ts.Minutes, ts.Seconds);
        }

        public static string CleanPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string p = path.Trim().Trim('"').Trim().Replace('/', '\\');
            if (Regex.IsMatch(p, @"^[A-Za-z]:$")) p += "\\";
            if (!Regex.IsMatch(p, @"^[A-Za-z]:\\") && !Regex.IsMatch(p, @"^\\\\[^\\?.]+\\[^\\]+")) return "";
            try { p = Path.GetFullPath(p); } catch { return ""; }
            if (Regex.IsMatch(p, @"^[A-Za-z]:\\$")) return p.ToUpperInvariant();
            return p.TrimEnd('\\');
        }

        public static bool IsRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return Regex.IsMatch(path, @"^[A-Za-z]:\\?$") || Regex.IsMatch(path, @"^\\\\[^\\]+\\[^\\]+\\?$");
        }

        public static bool IsSubPath(string child, string parent)
        {
            string c = child.TrimEnd('\\') + "\\";
            string p = parent.TrimEnd('\\') + "\\";
            return c.StartsWith(p, StringComparison.OrdinalIgnoreCase);
        }

        public static string ExistingParent(string p)
        {
            while (!string.IsNullOrEmpty(p) && !Directory.Exists(LongPath(p)))
            {
                int i = p.TrimEnd('\\').LastIndexOf('\\');
                if (i < 2) return null;
                p = p.Substring(0, i);
                if (p.EndsWith(":")) p += "\\";
            }
            return string.IsNullOrEmpty(p) ? null : p;
        }

        public static string RealPath(string p)
        {
            string e = ExistingParent(p);
            if (e == null) return p;
            string rest = p.Length > e.Length ? p.Substring(e.Length).Trim('\\') : "";
            IntPtr h = CreateFileW(LongPath(e), 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (h == NoHandle) return p;
            try
            {
                StringBuilder sb = new StringBuilder(32768);
                if (GetFinalPathNameByHandleW(h, sb, 32768, 0) == 0) return p;
                string r = sb.ToString();
                if (r.StartsWith(@"\\?\UNC\")) r = @"\\" + r.Substring(8);
                else if (r.StartsWith(@"\\?\")) r = r.Substring(4);
                return CombinePath(r, rest);
            }
            finally { CloseHandle(h); }
        }

        public static bool IsSameFile(string a, string b)
        {
            IntPtr x = CreateFileW(LongPath(a), 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
            if (x == NoHandle) return false;
            try
            {
                IntPtr y = CreateFileW(LongPath(b), 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
                if (y == NoHandle) return false;
                try
                {
                    INFO_FILE i, j;
                    if (!GetFileInformationByHandle(x, out i) || !GetFileInformationByHandle(y, out j)) return false;
                    return (i.IdxHigh | i.IdxLow) != 0 && i.Serial == j.Serial && i.IdxHigh == j.IdxHigh && i.IdxLow == j.IdxLow;
                }
                finally { CloseHandle(y); }
            }
            finally { CloseHandle(x); }
        }

        public static long[] GetSpaceInfo(string p)
        {
            string e = ExistingParent(p);
            if (e == null) return null;
            if (!e.EndsWith("\\")) e += "\\";
            ulong avail, tot, free;
            if (!GetDiskFreeSpaceExW(e, out avail, out tot, out free) || tot == 0) return null;
            uint s, b, x, y;
            long cluster = 4096;
            if (GetDiskFreeSpaceW(VolumeOf(p), out s, out b, out x, out y)) cluster = (long)s * b;
            return new long[] { (long)avail, (long)tot, cluster };
        }

        public static string VolumeOf(string p)
        {
            string e = ExistingParent(p);
            if (e == null) return "";
            StringBuilder sb = new StringBuilder(1024);
            return GetVolumePathNameW(RealPath(e), sb, 1024) ? sb.ToString() : e;
        }

        public static uint SerialOf(string p)
        {
            StringBuilder n = new StringBuilder(261), fs = new StringBuilder(261);
            uint ser, mc, fl;
            return GetVolumeInformationW(VolumeOf(p), n, 261, out ser, out mc, out fl, fs, 261) ? ser : 0;
        }

        public static string FormatOf(string p)
        {
            StringBuilder n = new StringBuilder(261), fs = new StringBuilder(261);
            uint ser, mc, fl;
            return GetVolumeInformationW(VolumeOf(p), n, 261, out ser, out mc, out fl, fs, 261) ? fs.ToString() : "";
        }

        public static Task<DiskInfo[]> GetDisksAsync()
        {
            return Task.Run(() => GetDisks());
        }

        public static DiskInfo[] GetDisks()
        {
            List<DiskInfo> list = new List<DiskInfo>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType == DriveType.CDRom || !d.IsReady || d.TotalSize == 0) continue;
                    DiskInfo k = new DiskInfo();
                    k.Nome = d.Name;
                    k.Formato = d.DriveFormat;
                    k.Tipo = d.DriveType == DriveType.Network ? "Rete"
                           : d.DriveType == DriveType.Removable ? "USB" : "Disco";
                    k.Etichetta = string.IsNullOrEmpty(d.VolumeLabel) ? k.Tipo : d.VolumeLabel;
                    k.Liberi = d.AvailableFreeSpace;
                    k.Totale = d.TotalSize;
                    k.UsatoPct = Math.Round((k.Totale - k.Liberi) * 100.0 / k.Totale, 1);
                    list.Add(k);
                }
                catch { }
            }
            return list.ToArray();
        }

        public static string ProgramPositionInside(string src)
        {
            if (string.IsNullOrEmpty(ProgramDir)) return null;
            string s = RealPath(src).TrimEnd('\\') + "\\";
            string p = RealPath(ProgramDir).TrimEnd('\\') + "\\";
            return p.StartsWith(s, StringComparison.OrdinalIgnoreCase)
                ? p.Substring(s.Length).TrimEnd('\\')
                : null;
        }

        private static bool IsRuntimeFile(string name, bool isDir)
        {
            if (isDir) return name.Equals("logs", StringComparison.OrdinalIgnoreCase);
            return name.Equals("queue.json", StringComparison.OrdinalIgnoreCase)
                || name.Equals("queue.json.tmp", StringComparison.OrdinalIgnoreCase)
                || name.Equals("config.json.tmp", StringComparison.OrdinalIgnoreCase)
                || name.Equals("danneggiati.txt", StringComparison.OrdinalIgnoreCase)
                || name.Equals("danneggiati.txt.tmp", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSystemRootFolder(string name)
        {
            return name.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)
                || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase);
        }

        public static bool ParseExclusions(string text, out string[] patterns, out string error)
        {
            error = "";
            List<string> list = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(text))
            {
                string[] parts = text.Split(new char[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string x = parts[i].Trim().Trim('"').Trim();
                    if (x.Length == 0) continue;
                    if (Regex.IsMatch(x, @"[\\/:|<>""]"))
                    {
                        error = "Scrivi solo il nome, senza percorso: " + x;
                        patterns = new string[0];
                        return false;
                    }
                    if (Regex.IsMatch(x, @"^[*?.]+$"))
                    {
                        error = "Così escluderesti tutto: " + x;
                        patterns = new string[0];
                        return false;
                    }
                    if (seen.Add(x)) list.Add(x);
                }
            }
            patterns = list.ToArray();
            return true;
        }

        public static bool MatchesPattern(string name, string pattern)
        {
            string rx = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(name, rx, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
        }

        private static bool IsExcluded(string name, string[] patterns)
        {
            if (patterns == null) return false;
            for (int i = 0; i < patterns.Length; i++)
                if (MatchesPattern(name, patterns[i])) return true;
            return false;
        }

        public static string ValidatePair(string src, string dst, string opMode, bool soloFile)
        {
            string vs = RealPath(src);
            string vd = RealPath(dst);
            if (string.Equals(vs.TrimEnd('\\'), vd.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                return "Origine e destinazione sono la stessa cartella:\n" + src;
            if (!soloFile && IsSubPath(vd, vs))
                return "La destinazione si trova dentro la cartella di partenza:\n" + src;
            if (!soloFile && opMode == "MOVE" && IsRoot(src))
                return "Per sicurezza non si può SPOSTARE un disco intero (" + src + "). Usa COPIA, oppure scegli le singole cartelle.";
            if (!soloFile && opMode == "MOVE" && ProgramPositionInside(src) != null)
                return "Questa cartella contiene Trasferisci Ovunque, che adesso è aperto: non può spostare sé stesso. Usa COPIA.\n" + src;
            if (ExistingParent(dst) == null)
                return "La destinazione non è raggiungibile (disco scollegato o rete assente?):\n" + dst;
            return "";
        }

        public static string GetPartFilePath(string finalDestPath)
        {
            string dir = Path.GetDirectoryName(finalDestPath);
            string name = Path.GetFileName(finalDestPath);
            return CombinePath(dir, "." + name + ".trasf.part");
        }

        public static string GetResumeMetaPath(string finalDestPath)
        {
            string dir = Path.GetDirectoryName(finalDestPath);
            string name = Path.GetFileName(finalDestPath);
            return CombinePath(dir, "." + name + ".trasf.resume");
        }

        public static bool HasValidResumePart(string finalDestPath, long srcLen, DateTime srcMtUtc, out long partLength)
        {
            partLength = 0;
            try
            {
                string partPath = GetPartFilePath(finalDestPath);
                string metaPath = GetResumeMetaPath(finalDestPath);
                FileInfo pf = new FileInfo(LongPath(partPath));
                if (!pf.Exists || pf.Length <= 0 || pf.Length > srcLen) return false;
                if (!File.Exists(LongPath(metaPath))) return false;
                string[] parts = File.ReadAllText(LongPath(metaPath), Encoding.UTF8).Trim().Split('|');
                if (parts.Length < 2) return false;
                long savedLen;
                long savedTicks;
                if (!long.TryParse(parts[0], out savedLen) || !long.TryParse(parts[1], out savedTicks)) return false;
                if (savedLen != srcLen || savedTicks != srcMtUtc.Ticks) return false;
                partLength = pf.Length;
                return true;
            }
            catch { return false; }
        }

        public static TransferPlan AnalyzePlan(string src, string dst, string[] extraDests, string[] fileNames, string[] excludes, ProgressTracker prog)
        {
            TransferPlan p = new TransferPlan();
            p.Src = src;
            p.Dst = dst;
            p.AllDests.Add(dst);
            if (extraDests != null)
            {
                for (int i = 0; i < extraDests.Length; i++)
                    if (!string.IsNullOrWhiteSpace(extraDests[i])) p.AllDests.Add(extraDests[i]);
            }
            p.SoloFile = fileNames != null && fileNames.Length > 0;
            if (!Directory.Exists(LongPath(src)))
            {
                p.Errori.Add("Origine non raggiungibile: " + src);
                return p;
            }

            HashSet<string> wanted = p.SoloFile ? new HashSet<string>(fileNames, StringComparer.OrdinalIgnoreCase) : null;
            string rootPath = Path.GetPathRoot(src) ?? "";
            bool isRoot = string.Equals(rootPath.TrimEnd('\\'), src.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            string progPos = p.SoloFile ? null : ProgramPositionInside(src);

            Stack<string> stack = new Stack<string>();
            stack.Push("");
            while (stack.Count > 0)
            {
                if (prog != null && prog.Annulla) return p;
                string rel = stack.Pop();
                p.Cartelle.Add(rel);

                Dictionary<string, FileSystemInfo> dstMap = new Dictionary<string, FileSystemInfo>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    DirectoryInfo dd = new DirectoryInfo(LongPath(CombinePath(dst, rel)));
                    if (dd.Exists)
                        foreach (FileSystemInfo f in dd.EnumerateFileSystemInfos()) dstMap[f.Name] = f;
                }
                catch (Exception ex)
                {
                    p.Errori.Add("Destinazione non leggibile: " + CombinePath(dst, rel) + " (" + ex.Message + ")");
                }

                try
                {
                    foreach (FileSystemInfo f in new DirectoryInfo(LongPath(CombinePath(src, rel))).EnumerateFileSystemInfos())
                    {
                        if (prog != null && prog.Annulla) return p;
                        bool isDir = (f.Attributes & FileAttributes.Directory) != 0;
                        string r = rel.Length == 0 ? f.Name : rel + "\\" + f.Name;
                        if (p.SoloFile && (isDir || !wanted.Contains(f.Name))) continue;
                        if (isRoot && isDir && rel.Length == 0 && IsSystemRootFolder(f.Name)) continue;
                        if (progPos != null && rel.Equals(progPos, StringComparison.OrdinalIgnoreCase) && IsRuntimeFile(f.Name, isDir)) continue;
                        if (!isDir && (f.Name.EndsWith(".trasf.part", StringComparison.OrdinalIgnoreCase) || f.Name.EndsWith(".trasf.resume", StringComparison.OrdinalIgnoreCase))) continue;
                        if (!p.SoloFile && IsExcluded(f.Name, excludes))
                        {
                            if (isDir) { p.CartelleEscluse++; p.NomiCartelleEscluse.Add(f.Name); }
                            else { p.FileEsclusi++; p.NomiFileEsclusi.Add(f.Name); }
                            continue;
                        }
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0) { p.Collegamenti++; continue; }
                        if (isDir) { stack.Push(r); continue; }

                        PlanEntry v = new PlanEntry();
                        v.Rel = r;
                        v.Len = ((FileInfo)f).Length;
                        v.Mt = f.LastWriteTimeUtc;

                        FileSystemInfo existing;
                        if (dstMap.TryGetValue(f.Name, out existing))
                        {
                            FileInfo gf = existing as FileInfo;
                            v.DMt = existing.LastWriteTimeUtc;
                            v.DLen = gf == null ? 0 : gf.Length;
                            if (gf == null)
                            {
                                v.Stato = FileState.Diverso;
                                v.Nota = "a destinazione c'è una cartella con questo nome";
                            }
                            else if (v.DLen == v.Len && DateMatches(v.Mt, v.DMt))
                            {
                                v.Stato = FileState.Uguale;
                            }
                            else
                            {
                                v.Stato = FileState.Diverso;
                            }
                        }
                        else
                        {
                            long partLen;
                            if (HasValidResumePart(CombinePath(dst, r), v.Len, v.Mt, out partLen))
                            {
                                v.Stato = FileState.Nuovo;
                                v.Parziale = true;
                                v.DLen = partLen;
                            }
                        }

                        p.Voci.Add(v);
                        if (prog != null) prog.File++;
                    }
                }
                catch (Exception ex)
                {
                    p.Errori.Add("Cartella non leggibile: " + CombinePath(src, rel) + " (" + ex.Message + ")");
                }
            }

            if (p.SoloFile)
            {
                for (int i = 0; i < fileNames.Length; i++)
                {
                    bool found = false;
                    for (int k = 0; k < p.Voci.Count; k++)
                        if (p.Voci[k].Rel.Equals(fileNames[i], StringComparison.OrdinalIgnoreCase)) { found = true; break; }
                    if (!found) p.Errori.Add("File non trovato nell'origine: " + fileNames[i]);
                }
            }
            return p;
        }

        public static string[] FindQueueCollisions(IEnumerable<TransferPlan> plans)
        {
            List<string> collisions = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TransferPlan p in plans)
            {
                for (int d = 0; d < p.AllDests.Count; d++)
                {
                    string baseReal = RealPath(p.AllDests[d]);
                    for (int i = 0; i < p.Voci.Count; i++)
                    {
                        string key = CombinePath(baseReal, p.Voci[i].Rel);
                        if (!seen.Add(key)) collisions.Add(key);
                    }
                }
            }
            return collisions.ToArray();
        }

        public static void WriteTextAtomic(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(LongPath(dir)))
                Directory.CreateDirectory(LongPath(dir));
            string tmp = path + ".tmp";
            string tmpLong = LongPath(tmp);
            string dstLong = LongPath(path);
            File.WriteAllText(tmpLong, text, new UTF8Encoding(true));
            // MoveFileExW con MOVEFILE_REPLACE_EXISTING (1) | MOVEFILE_WRITE_THROUGH (8): atomico e compatibile \\?\ e SMB
            if (!MoveFileExW(tmpLong, dstLong, 9u))
            {
                if (File.Exists(dstLong))
                {
                    File.SetAttributes(dstLong, FileAttributes.Normal);
                    File.Delete(dstLong);
                }
                File.Move(tmpLong, dstLong);
            }
        }

        public static bool IsSendToInstalled()
        {
            string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SendTo), "Trasferisci Ovunque.lnk");
            return File.Exists(link);
        }

        public static void SetSendToInstalled(bool install, string exePath)
        {
            string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SendTo), "Trasferisci Ovunque.lnk");
            if (!install)
            {
                if (File.Exists(link)) File.Delete(link);
                return;
            }
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("WScript.Shell non disponibile.");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object sc = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { link });
                Type scType = sc.GetType();
                scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { exePath });
                scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(exePath) });
                scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "Apri con Trasferisci Ovunque" });
                scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
            }
            finally
            {
                try { Marshal.ReleaseComObject(shell); } catch { }
            }
        }
    }
}
