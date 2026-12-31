using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace TrasferisciOvunque
{
    public enum FileState
    {
        Nuovo = 0,
        Uguale = 1,
        Diverso = 2
    }

    public sealed class DiskInfo
    {
        public string Nome { get; set; }
        public string Etichetta { get; set; }
        public string Formato { get; set; }
        public string Tipo { get; set; }
        public long Liberi { get; set; }
        public long Totale { get; set; }
        public double UsatoPct { get; set; }

        public string TitoloBreve
        {
            get
            {
                string letter = Nome != null && Nome.Length >= 2 ? Nome.Substring(0, 2) : (Nome ?? "");
                return letter + " " + Etichetta;
            }
        }
    }

    public sealed class PlanEntry
    {
        public string Rel;
        public long Len;
        public DateTime Mt;
        public FileState Stato;
        public long DLen;
        public DateTime DMt;
        public bool Parziale;
        public bool Ok;
        public string Nota;
        public bool Rotto;
        public string Checksum;
        // Destinazioni in cui il file c'era già ed è stato accettato solo per dimensione e data (non riscritto in questo giro).
        public List<string> GiaPresentiIn;
    }

    public sealed class TransferPlan
    {
        public string Src;
        public string Dst;
        public List<string> AllDests;
        public bool SoloFile;
        public List<PlanEntry> Voci;
        public List<string> Cartelle;
        public List<string> Errori;
        public int Collegamenti;
        public int FileEsclusi;
        public int CartelleEscluse;
        public HashSet<string> NomiFileEsclusi;
        public HashSet<string> NomiCartelleEscluse;

        public TransferPlan()
        {
            AllDests = new List<string>();
            Voci = new List<PlanEntry>();
            Cartelle = new List<string>();
            Errori = new List<string>();
            NomiFileEsclusi = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            NomiCartelleEscluse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public int Conta(FileState s)
        {
            int n = 0;
            for (int i = 0; i < Voci.Count; i++) if (Voci[i].Stato == s) n++;
            return n;
        }

        public long Peso(FileState s)
        {
            long n = 0;
            for (int i = 0; i < Voci.Count; i++) if (Voci[i].Stato == s) n += Voci[i].Len;
            return n;
        }

        public long PesoTotale
        {
            get
            {
                long n = 0;
                for (int i = 0; i < Voci.Count; i++) n += Voci[i].Len;
                return n;
            }
        }

        public long FilePiuGrande
        {
            get
            {
                long m = 0;
                for (int i = 0; i < Voci.Count; i++) if (Voci[i].Len > m) m = Voci[i].Len;
                return m;
            }
        }

        private static long RoundCluster(long b, long c)
        {
            return c <= 0 ? b : (b + c - 1) / c * c;
        }

        public long SpazioServe(long blocco, bool sostituisci)
        {
            long n = 0;
            for (int i = 0; i < Voci.Count; i++)
            {
                PlanEntry v = Voci[i];
                if (v.Stato == FileState.Nuovo)
                    n += RoundCluster(v.Len, blocco) - (v.Parziale ? RoundCluster(v.DLen, blocco) : 0);
                else if (v.Stato == FileState.Diverso && sostituisci)
                    n += Math.Max(0L, RoundCluster(v.Len, blocco) - RoundCluster(v.DLen, blocco));
            }
            return Math.Max(0L, n);
        }
    }

    public sealed class ProgressTracker
    {
        public volatile bool Annulla;
        public volatile int File;
        public volatile string Corrente = "";
        private long _bytes;

        public long Byte { get { return System.Threading.Interlocked.Read(ref _bytes); } }
        public void AddBytes(long n) { System.Threading.Interlocked.Add(ref _bytes, n); }
        public void Reset()
        {
            System.Threading.Interlocked.Exchange(ref _bytes, 0);
            File = 0;
            Corrente = "";
        }
    }

    public sealed class FileTransferView : INotifyPropertyChanged
    {
        private long _copied;
        private string _status;
        private string _checksum;
        private string _note;
        private bool _needsAttention;

        public string RelPath { get; set; }
        public long Size { get; set; }
        public string SizeText { get { return NativeStorage.FormatSize(Size); } }

        public long Copied
        {
            get { return _copied; }
            set
            {
                if (_copied != value)
                {
                    _copied = value;
                    OnChanged("Copied");
                    OnChanged("ProgressPct");
                    OnChanged("ProgressText");
                }
            }
        }

        public double ProgressPct
        {
            get
            {
                if (Size <= 0) return Status == "Verificato" || Status == "Copiato" || Status == "Già presente" ? 100.0 : 0.0;
                double p = _copied * 100.0 / Size;
                return p > 100.0 ? 100.0 : (p < 0.0 ? 0.0 : p);
            }
        }

        public string ProgressText
        {
            get
            {
                if (_status == "Verificato" || _status == "Copiato" || _status == "Già presente" ||
                    _status == "Saltato" || _status == "Illeggibile" || _status == "Errore")
                    return _status;
                if (_status == "Verifica") return "Verifica...";
                return string.Format("{0:0}%", ProgressPct);
            }
        }

        public string StatusBarColor
        {
            get
            {
                if (_status == "Verificato" || _status == "Copiato") return "#15803D";
                if (_status == "Già presente") return "#1E3A5F";
                if (_status == "Verifica") return "#6D28D9";
                if (_status == "Saltato") return "#92400E";
                if (_status == "Illeggibile" || _status == "Errore") return "#B91C1C";
                return "#0284C7";
            }
        }

        public string Status
        {
            get { return _status; }
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnChanged("Status");
                    OnChanged("ProgressPct");
                    OnChanged("ProgressText");
                    OnChanged("StatusBarColor");
                }
            }
        }

        public string Checksum
        {
            get { return _checksum; }
            set { if (_checksum != value) { _checksum = value; OnChanged("Checksum"); } }
        }

        public string Note
        {
            get { return _note; }
            set { if (_note != value) { _note = value; OnChanged("Note"); } }
        }

        public bool NeedsAttention
        {
            get { return _needsAttention; }
            set { if (_needsAttention != value) { _needsAttention = value; OnChanged("NeedsAttention"); } }
        }

        public FileTransferView()
        {
            _status = "In attesa";
            _checksum = "";
            _note = "";
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnChanged(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class TransferJob : INotifyPropertyChanged
    {
        private string _stato;
        private double _progressPct;
        private string _speedText;
        private string _etaText;
        private int _filesDone;
        private int _filesTotal;
        private long _bytesDone;
        private long _bytesTotal;
        private bool _needsAttention;
        private string _summaryText;
        private string _spaceAfterText;

        public string Id { get; set; }
        public string Kind { get; set; } // Folder | Files
        public string SourcePath { get; set; }
        public List<string> FileNames { get; set; }
        public string DestPath { get; set; }
        public List<string> ExtraDestPaths { get; set; }
        public string OpMode { get; set; } // COPY | MOVE
        public string SpeedMode { get; set; } // GENTLE | NORMAL | FAST | DAMAGED
        public bool VerifyHash { get; set; }
        public HashKind HashMode { get; set; }
        public bool SaveChecksums { get; set; }
        public string Conflitti { get; set; } // LASCIA | SOSTITUISCI
        public List<string> Escludi { get; set; }
        public bool Riprova { get; set; }
        public long Bytes { get; set; }
        public string LastOutcome { get; set; } // "", OK, AVVISI, ERRORE, ANNULLATO, SCOLLEGATO

        public ObservableCollection<FileTransferView> Files { get; private set; }
        public ObservableCollection<string> LogLines { get; private set; }
        public List<double> SpeedHistoryMBs { get; private set; }

        public TransferJob()
        {
            Id = Guid.NewGuid().ToString();
            Kind = "Folder";
            FileNames = new List<string>();
            ExtraDestPaths = new List<string>();
            OpMode = "COPY";
            SpeedMode = "NORMAL";
            VerifyHash = true;
            HashMode = HashKind.Xxh64;
            Conflitti = "LASCIA";
            Escludi = new List<string>();
            Bytes = -1;
            LastOutcome = "";
            _stato = "In attesa";
            _speedText = "—";
            _etaText = "—";
            _summaryText = "";
            _spaceAfterText = "";
            Files = new ObservableCollection<FileTransferView>();
            LogLines = new ObservableCollection<string>();
            SpeedHistoryMBs = new List<double>();
        }

        public List<string> AllDestinations()
        {
            List<string> all = new List<string>();
            if (!string.IsNullOrWhiteSpace(DestPath)) all.Add(DestPath);
            for (int i = 0; i < ExtraDestPaths.Count; i++)
            {
                string d = ExtraDestPaths[i];
                if (!string.IsNullOrWhiteSpace(d)) all.Add(d);
            }
            return all;
        }

        public string NameLabel
        {
            get
            {
                if (Kind == "Files")
                {
                    if (FileNames.Count == 1) return FileNames[0];
                    return string.Format("{0} file", FileNames.Count);
                }
                string p = (SourcePath ?? "").TrimEnd('\\');
                string name = Path.GetFileName(p);
                return string.IsNullOrEmpty(name) ? p : name;
            }
        }

        public string OrigineLabel
        {
            get
            {
                if (Kind == "Files")
                {
                    if (FileNames.Count == 1) return Path.Combine(SourcePath ?? "", FileNames[0]);
                    return string.Format("{0} file da {1}", FileNames.Count, SourcePath);
                }
                return SourcePath ?? "";
            }
        }

        public string DestLabel
        {
            get
            {
                if (ExtraDestPaths.Count == 0) return DestPath ?? "";
                return string.Format("{0}  (+{1} dest.)", DestPath, ExtraDestPaths.Count);
            }
        }

        public string AzioneLabel { get { return OpMode == "MOVE" ? "SPOSTA" : "COPIA"; } }

        public string SpeedModeLabel
        {
            get
            {
                switch (SpeedMode)
                {
                    case "GENTLE": return "Delicata";
                    case "FAST": return "Veloce";
                    case "DAMAGED": return "Disco danneggiato";
                    default: return "Normale";
                }
            }
        }

        public string SizeLabel { get { return NativeStorage.FormatSize(_bytesTotal > 0 ? _bytesTotal : Bytes); } }

        public string FilesCountLabel
        {
            get
            {
                if (_filesTotal <= 0) return "—";
                return string.Format("{0} / {1}", _filesDone, _filesTotal);
            }
        }

        public string Stato
        {
            get { return _stato; }
            set
            {
                if (_stato != value)
                {
                    _stato = value;
                    OnChanged("Stato");
                    OnChanged("IsCompleted");
                    OnChanged("IsActive");
                    OnChanged("StatusBarColor");
                }
            }
        }

        public bool IsCompleted
        {
            get
            {
                if (string.IsNullOrEmpty(_stato)) return false;
                return _stato.StartsWith("Completato", StringComparison.OrdinalIgnoreCase)
                    || _stato.Equals("Verificato", StringComparison.OrdinalIgnoreCase);
            }
        }

        public bool IsActive { get { return _stato == "In corso..." || _stato == "In pausa" || _stato == "Verifica..."; } }

        public string StatusBarColor
        {
            get
            {
                if (string.IsNullOrEmpty(_stato)) return "#0284C7";
                if (_stato.StartsWith("Errore", StringComparison.OrdinalIgnoreCase)) return "#B91C1C";
                if (_stato.IndexOf("illeggibil", StringComparison.OrdinalIgnoreCase) >= 0 || _stato.IndexOf("lasciat", StringComparison.OrdinalIgnoreCase) >= 0 || _stato.IndexOf("restat", StringComparison.OrdinalIgnoreCase) >= 0) return "#B45309";
                if (_stato.Equals("Verificato", StringComparison.OrdinalIgnoreCase) || _stato.Equals("Completato", StringComparison.OrdinalIgnoreCase)) return "#15803D";
                if (_stato.Equals("In pausa", StringComparison.OrdinalIgnoreCase)) return "#6D28D9";
                return "#0284C7";
            }
        }

        public double ProgressPct
        {
            get { return _progressPct; }
            set
            {
                if (Math.Abs(_progressPct - value) > 0.05)
                {
                    _progressPct = value;
                    OnChanged("ProgressPct");
                    OnChanged("ProgressText");
                }
            }
        }

        public string ProgressText { get { return IsCompleted ? "100%" : string.Format("{0:0}%", _progressPct); } }

        public string SpeedText
        {
            get { return _speedText; }
            set { if (_speedText != value) { _speedText = value; OnChanged("SpeedText"); } }
        }

        public string EtaText
        {
            get { return _etaText; }
            set { if (_etaText != value) { _etaText = value; OnChanged("EtaText"); } }
        }

        public int FilesDone
        {
            get { return _filesDone; }
            set { if (_filesDone != value) { _filesDone = value; OnChanged("FilesDone"); OnChanged("FilesCountLabel"); } }
        }

        public int FilesTotal
        {
            get { return _filesTotal; }
            set { if (_filesTotal != value) { _filesTotal = value; OnChanged("FilesTotal"); OnChanged("FilesCountLabel"); } }
        }

        public long BytesDone
        {
            get { return _bytesDone; }
            set { if (_bytesDone != value) { _bytesDone = value; OnChanged("BytesDone"); } }
        }

        public long BytesTotal
        {
            get { return _bytesTotal; }
            set { if (_bytesTotal != value) { _bytesTotal = value; OnChanged("BytesTotal"); OnChanged("SizeLabel"); } }
        }

        public bool NeedsAttention
        {
            get { return _needsAttention; }
            set { if (_needsAttention != value) { _needsAttention = value; OnChanged("NeedsAttention"); } }
        }

        public string SummaryText
        {
            get { return _summaryText; }
            set { if (_summaryText != value) { _summaryText = value; OnChanged("SummaryText"); } }
        }

        public string SpaceAfterText
        {
            get { return _spaceAfterText; }
            set { if (_spaceAfterText != value) { _spaceAfterText = value; OnChanged("SpaceAfterText"); } }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public void OnChanged(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class FavoriteEntry
    {
        public string Label { get; set; }
        public string Path { get; set; }
    }

    public sealed class AppConfig
    {
        public bool KeepAwake { get; set; }
        public bool PlaySound { get; set; }
        public bool SendNtfy { get; set; }
        public string NtfyTopic { get; set; }
        public bool CreateSubfolder { get; set; }
        public bool VerifyOnCopy { get; set; }
        public bool SaveChecksums { get; set; }
        public bool ConfirmOnClose { get; set; }
        public string DefaultHashMode { get; set; }
        public List<FavoriteEntry> Favorites { get; set; }

        public AppConfig()
        {
            KeepAwake = true;
            PlaySound = true;
            SendNtfy = false;
            NtfyTopic = "";
            CreateSubfolder = true;
            VerifyOnCopy = true;
            SaveChecksums = false;
            ConfirmOnClose = true;
            DefaultHashMode = "XXH64";
            Favorites = new List<FavoriteEntry>();
        }

        public static AppConfig CreateDefault()
        {
            AppConfig c = new AppConfig();
            c.Favorites.Add(new FavoriteEntry { Label = "Desktop", Path = Environment.GetFolderPath(Environment.SpecialFolder.Desktop) });
            c.Favorites.Add(new FavoriteEntry { Label = "Documenti", Path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) });
            c.Favorites.Add(new FavoriteEntry { Label = "Video", Path = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) });
            return c;
        }
    }

    public static class StatePersistence
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };

        public static AppConfig LoadConfig(string configPath)
        {
            AppConfig c = AppConfig.CreateDefault();
            if (!File.Exists(configPath)) return c;
            try
            {
                string raw = File.ReadAllText(configPath, Encoding.UTF8);
                Dictionary<string, object> d = Json.Deserialize<Dictionary<string, object>>(raw);
                if (d == null) return c;
                c.KeepAwake = ReadBool(d, "KeepAwake", c.KeepAwake);
                c.PlaySound = ReadBool(d, "PlaySound", c.PlaySound);
                c.SendNtfy = ReadBool(d, "SendNtfy", c.SendNtfy);
                c.CreateSubfolder = ReadBool(d, "CreateSubfolder", c.CreateSubfolder);
                c.VerifyOnCopy = ReadBool(d, "VerifyOnCopy", c.VerifyOnCopy);
                c.SaveChecksums = ReadBool(d, "SaveChecksums", c.SaveChecksums);
                c.ConfirmOnClose = ReadBool(d, "ConfirmOnClose", c.ConfirmOnClose);
                c.NtfyTopic = ReadString(d, "NtfyTopic", "");
                c.DefaultHashMode = ReadString(d, "DefaultHashMode", "XXH64");

                object favObj;
                if (d.TryGetValue("Favorites", out favObj) && favObj != null)
                {
                    object[] arr = favObj as object[];
                    if (arr == null && favObj is System.Collections.ArrayList)
                        arr = ((System.Collections.ArrayList)favObj).ToArray();
                    if (arr != null)
                    {
                        List<FavoriteEntry> list = new List<FavoriteEntry>();
                        for (int i = 0; i < arr.Length; i++)
                        {
                            Dictionary<string, object> fd = arr[i] as Dictionary<string, object>;
                            if (fd == null) continue;
                            string lbl = ReadString(fd, "Label", "");
                            string pth = ReadString(fd, "Path", "");
                            if (!string.IsNullOrWhiteSpace(lbl) && !string.IsNullOrWhiteSpace(pth))
                                list.Add(new FavoriteEntry { Label = lbl, Path = pth });
                        }
                        c.Favorites = list;
                    }
                }
            }
            catch { }
            return c;
        }

        public static void SaveConfig(string configPath, AppConfig c)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["KeepAwake"] = c.KeepAwake;
            d["PlaySound"] = c.PlaySound;
            d["SendNtfy"] = c.SendNtfy;
            d["NtfyTopic"] = c.NtfyTopic ?? "";
            d["CreateSubfolder"] = c.CreateSubfolder;
            d["VerifyOnCopy"] = c.VerifyOnCopy;
            d["SaveChecksums"] = c.SaveChecksums;
            d["ConfirmOnClose"] = c.ConfirmOnClose;
            d["DefaultHashMode"] = c.DefaultHashMode ?? "XXH64";

            List<Dictionary<string, object>> favs = new List<Dictionary<string, object>>();
            for (int i = 0; i < c.Favorites.Count; i++)
            {
                Dictionary<string, object> fd = new Dictionary<string, object>();
                fd["Label"] = c.Favorites[i].Label;
                fd["Path"] = c.Favorites[i].Path;
                favs.Add(fd);
            }
            d["Favorites"] = favs;
            NativeStorage.WriteTextAtomic(configPath, Json.Serialize(d));
        }

        public static void SaveQueue(string queuePath, IEnumerable<TransferJob> jobs)
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            foreach (TransferJob j in jobs)
            {
                if (j == null || j.IsCompleted) continue;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["Kind"] = j.Kind;
                d["SourcePath"] = j.SourcePath;
                d["FileNames"] = j.FileNames.ToArray();
                d["DestPath"] = j.DestPath;
                d["ExtraDestPaths"] = j.ExtraDestPaths.ToArray();
                d["OpMode"] = j.SpeedMode == "DAMAGED" ? "COPY" : j.OpMode;
                d["SpeedMode"] = j.SpeedMode;
                d["Completo"] = j.VerifyHash;
                d["VerifyHash"] = j.VerifyHash;
                d["HashMode"] = HashFactory.Label(j.HashMode);
                d["SaveChecksums"] = j.SaveChecksums;
                d["Conflitti"] = j.Conflitti;
                d["Bytes"] = j.Bytes;
                d["Escludi"] = j.Escludi.ToArray();
                list.Add(d);
            }

            if (list.Count == 0)
            {
                try { if (File.Exists(queuePath)) File.Delete(queuePath); } catch { }
                return;
            }
            NativeStorage.WriteTextAtomic(queuePath, Json.Serialize(list));
        }

        public static List<TransferJob> LoadQueue(string queuePath)
        {
            List<TransferJob> result = new List<TransferJob>();
            if (!File.Exists(queuePath)) return result;
            try
            {
                string raw = File.ReadAllText(queuePath, Encoding.UTF8);
                object parsed = Json.DeserializeObject(raw);
                List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();
                if (parsed is object[])
                {
                    foreach (object o in (object[])parsed)
                        if (o is Dictionary<string, object>) items.Add((Dictionary<string, object>)o);
                }
                else if (parsed is Dictionary<string, object>)
                {
                    items.Add((Dictionary<string, object>)parsed);
                }

                for (int i = 0; i < items.Count; i++)
                {
                    Dictionary<string, object> d = items[i];
                    string src = NativeStorage.CleanPath(ReadString(d, "SourcePath", ""));
                    string dst = NativeStorage.CleanPath(ReadString(d, "DestPath", ""));
                    if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(dst)) continue;

                    TransferJob j = new TransferJob();
                    j.Kind = ReadString(d, "Kind", "Folder") == "Files" ? "Files" : "Folder";
                    j.SourcePath = src;
                    j.DestPath = dst;
                    j.FileNames = ReadStringList(d, "FileNames");
                    List<string> extras = ReadStringList(d, "ExtraDestPaths");
                    for (int k = 0; k < extras.Count; k++)
                    {
                        string ce = NativeStorage.CleanPath(extras[k]);
                        if (!string.IsNullOrEmpty(ce)) j.ExtraDestPaths.Add(ce);
                    }
                    string sp = ReadString(d, "SpeedMode", "NORMAL");
                    if (sp != "GENTLE" && sp != "FAST" && sp != "DAMAGED") sp = "NORMAL";
                    j.SpeedMode = sp;
                    string op = ReadString(d, "OpMode", "COPY");
                    j.OpMode = (op == "MOVE" && sp != "DAMAGED") ? "MOVE" : "COPY";
                    j.VerifyHash = d.ContainsKey("VerifyHash")
                        ? ReadBool(d, "VerifyHash", true)
                        : ReadBool(d, "Completo", j.OpMode == "MOVE");
                    if (j.OpMode == "MOVE") j.VerifyHash = true;
                    j.HashMode = HashFactory.Parse(ReadString(d, "HashMode", "XXH64"));
                    j.SaveChecksums = ReadBool(d, "SaveChecksums", false);
                    j.Conflitti = ReadString(d, "Conflitti", "LASCIA") == "SOSTITUISCI" ? "SOSTITUISCI" : "LASCIA";
                    j.Bytes = ReadLong(d, "Bytes", -1);
                    j.Escludi = ReadStringList(d, "Escludi");
                    result.Add(j);
                }
            }
            catch { }
            return result;
        }

        private static bool ReadBool(Dictionary<string, object> d, string key, bool def)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return def;
            if (v is bool) return (bool)v;
            bool b;
            return bool.TryParse(v.ToString(), out b) ? b : def;
        }

        private static string ReadString(Dictionary<string, object> d, string key, string def)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return def;
            return v.ToString();
        }

        private static long ReadLong(Dictionary<string, object> d, string key, long def)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return def;
            long l;
            return long.TryParse(v.ToString(), out l) ? l : def;
        }

        private static List<string> ReadStringList(Dictionary<string, object> d, string key)
        {
            List<string> list = new List<string>();
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return list;
            object[] arr = v as object[];
            if (arr != null)
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] != null && !string.IsNullOrWhiteSpace(arr[i].ToString()))
                        list.Add(arr[i].ToString());
                }
            }
            else if (v is string && !string.IsNullOrWhiteSpace((string)v))
            {
                list.Add((string)v);
            }
            return list;
        }
    }
}
