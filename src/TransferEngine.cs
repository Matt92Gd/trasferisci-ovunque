using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TrasferisciOvunque
{
    public sealed class TransferResult
    {
        public string Esito { get; set; } // OK, AVVISI, ERRORE, ANNULLATO, SCOLLEGATO
        public string Stato { get; set; }
        public string Testo { get; set; }
        public int CopiedCount { get; set; }
        public int VerifiedCount { get; set; }
        public int SkippedSameCount { get; set; }
        public int SkippedDiffCount { get; set; }
        public int ErrorCount { get; set; }
        public int BrokenCount { get; set; }
        public long BytesResumed { get; set; }
        public string ChecksumManifestPath { get; set; }
    }

    public sealed class TransferCallbacks
    {
        public Action<PlanEntry, long, string, string, string> OnFileUpdate; // entry, copiedBytes, status, checksum, note
        public Action<string> OnLogLine;
        public Action<long, long, double, string> OnProgress; // bytesDone, bytesTotal, currentSpeedBps, currentFile
    }

    public sealed class TransferEngine
    {
        // Hook opzionale usato SOLO dalle prove automatiche per simulare corruzione di un file prima della verifica.
        public static Action<string, string> TestCorruptPartBeforeVerify = null;

        // Hook usato SOLO dalle prove automatiche: simula un errore imprevisto dentro il motore, a lavoro iniziato.
        public static bool TestThrowUnexpected = false;

        private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(true);
        private volatile bool _cancelRequested;
        private long _bytesDone;
        private long _bytesResumed;

        public bool IsPaused { get { return !_pauseGate.IsSet; } }
        public bool IsCancelRequested { get { return _cancelRequested; } }
        public long BytesDone { get { return Interlocked.Read(ref _bytesDone); } }
        public long BytesResumed { get { return Interlocked.Read(ref _bytesResumed); } }

        public void Pause()
        {
            _pauseGate.Reset();
        }

        public void Resume()
        {
            _pauseGate.Set();
        }

        public void Cancel()
        {
            _cancelRequested = true;
            _pauseGate.Set();
        }

        // Da chiamare all'inizio di ogni giro di coda: toglie l'annullamento e la pausa rimasti dal giro precedente.
        // NON va chiamato a ogni lavoro, altrimenti un "Interrompi" premuto tra un lavoro e l'altro andrebbe perso.
        public void ResetControls()
        {
            _cancelRequested = false;
            _pauseGate.Set();
            ResetCounters();
        }

        private void ResetCounters()
        {
            Interlocked.Exchange(ref _bytesDone, 0);
            Interlocked.Exchange(ref _bytesResumed, 0);
        }

        public static void SendNtfyNumericOnly(string topic, string title, string message, string tag)
        {
            if (string.IsNullOrWhiteSpace(topic)) return;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://ntfy.sh");
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = 10000;
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["topic"] = topic.Trim();
                payload["title"] = title;
                payload["message"] = message;
                payload["priority"] = 3;
                payload["tags"] = new string[] { tag };
                string json = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(payload);
                byte[] data = Encoding.UTF8.GetBytes(json);
                using (Stream st = req.GetRequestStream()) st.Write(data, 0, data.Length);
                using (WebResponse resp = req.GetResponse()) { }
            }
            catch { }
        }

        public Task<TransferResult> ExecuteJobAsync(
            TransferJob job,
            TransferPlan plan,
            string reportFile,
            string damagedRegistryPath,
            TransferCallbacks cb)
        {
            return Task.Run(() => ExecuteJob(job, plan, reportFile, damagedRegistryPath, cb));
        }

        // Un errore non previsto non deve uscire dal motore: farebbe chiudere il programma a metà coda.
        // Il lavoro finisce come ERRORE (quindi SPOSTA non toglie altri originali) e la coda può continuare.
        public TransferResult ExecuteJob(
            TransferJob job,
            TransferPlan plan,
            string reportFile,
            string damagedRegistryPath,
            TransferCallbacks cb)
        {
            try
            {
                return ExecuteJobCore(job, plan, reportFile, damagedRegistryPath, cb);
            }
            catch (Exception ex)
            {
                string dettagli = ErrorLog.Save("motore di copia", ex);
                string testo = "Errore imprevisto: " + ex.Message + ". Il lavoro si è fermato; i file già copiati restano dove sono."
                    + (job != null && job.OpMode == "MOVE" ? " Gli originali vengono tolti solo dopo la verifica: controlla origine e destinazione prima di riprovare." : "")
                    + (dettagli != null ? " Dettagli in " + dettagli : "");
                try { if (cb != null && cb.OnLogLine != null) cb.OnLogLine("ERRORE imprevisto: " + ex.GetType().Name + ": " + ex.Message); } catch { }
                try
                {
                    if (!string.IsNullOrEmpty(reportFile))
                    {
                        string rDir = Path.GetDirectoryName(reportFile);
                        if (!string.IsNullOrEmpty(rDir) && !Directory.Exists(rDir)) Directory.CreateDirectory(rDir);
                        File.AppendAllText(reportFile,
                            (job != null ? job.AzioneLabel + ": " + job.OrigineLabel + "\r\n" : "") + "   ESITO: " + testo + "\r\n\r\n",
                            new UTF8Encoding(true));
                    }
                }
                catch { }
                TransferResult tr = new TransferResult();
                tr.Esito = "ERRORE";
                tr.Stato = "Errore imprevisto";
                tr.Testo = testo;
                tr.BytesResumed = BytesResumed;
                return tr;
            }
        }

        private TransferResult ExecuteJobCore(
            TransferJob job,
            TransferPlan plan,
            string reportFile,
            string damagedRegistryPath,
            TransferCallbacks cb)
        {
            ResetCounters();
            List<string> lines = new List<string>();
            bool overwrite = job.Conflitti == "SOSTITUISCI";
            bool move = job.OpMode == "MOVE";
            bool verify = job.VerifyHash || move;
            List<string> dests = job.AllDestinations();

            lines.Add(job.AzioneLabel + ": " + job.OrigineLabel);
            for (int i = 0; i < dests.Count; i++)
                lines.Add((i == 0 ? "   verso: " : "   + dest.: ") + dests[i]);
            lines.Add("   motore: " + job.SpeedModeLabel + " · hash " + HashFactory.Label(job.HashMode) + (verify ? " (verifica su disco)" : " (al volo)"));

            Action<string> log = (msg) =>
            {
                lines.Add("   " + msg);
                if (cb != null && cb.OnLogLine != null) cb.OnLogLine(msg);
            };

            Func<string, string, string, TransferResult> finish = (esito, stato, testo) =>
            {
                lines.Add("   ESITO: " + testo);
                lines.Add("");
                try
                {
                    if (!string.IsNullOrEmpty(reportFile))
                    {
                        string rDir = Path.GetDirectoryName(reportFile);
                        if (!string.IsNullOrEmpty(rDir) && !Directory.Exists(rDir)) Directory.CreateDirectory(rDir);
                        File.AppendAllText(reportFile, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(true));
                    }
                }
                catch { }
                TransferResult tr = new TransferResult();
                tr.Esito = esito;
                tr.Stato = stato;
                tr.Testo = testo;
                tr.BytesResumed = BytesResumed;
                return tr;
            };

            if (_cancelRequested)
                return finish("ANNULLATO", "Interrotto", "Interrotto prima di iniziare. Non è stato toccato niente.");

            if (TestThrowUnexpected)
                throw new InvalidOperationException("guasto finto per le prove automatiche");

            if (move && job.SpeedMode == "DAMAGED")
                return finish("ERRORE", "Errore: solo COPIA", "Da un disco danneggiato si può solo COPIARE. Non è stato toccato niente.");

            if (!NativeStorage.DirectoryExists(job.SourcePath))
                return finish("SCOLLEGATO", "Interrotto: scollegato", "L'origine non è raggiungibile. Non è stato toccato niente.");

            for (int i = 0; i < dests.Count; i++)
            {
                if (NativeStorage.ExistingParent(dests[i]) == null)
                    return finish("SCOLLEGATO", "Interrotto: scollegato", "Destinazione non raggiungibile: " + dests[i]);
                long[] sp = NativeStorage.GetSpaceInfo(dests[i]);
                if (sp != null && plan.SpazioServe(sp[2], overwrite) > sp[0])
                    return finish("ERRORE", "Errore: spazio", "Spazio insufficiente in " + dests[i] + ". Non è stato copiato niente.");
            }

            // Crea destinazioni e verifica che nessuna sia la stessa cartella dell'origine
            for (int i = 0; i < dests.Count; i++)
            {
                try
                {
                    Directory.CreateDirectory(NativeStorage.LongPath(dests[i]));
                    string probeName = "~prova_" + Guid.NewGuid().ToString("N") + ".tmp";
                    string probeDst = NativeStorage.LongPath(NativeStorage.CombinePath(dests[i], probeName));
                    File.WriteAllText(probeDst, "prova");
                    bool same;
                    try
                    {
                        same = File.Exists(NativeStorage.LongPath(NativeStorage.CombinePath(job.SourcePath, probeName)));
                    }
                    finally { try { File.Delete(probeDst); } catch { } }
                    if (same)
                        return finish("ERRORE", "Errore: stessa cartella", "Origine e destinazione sono la stessa cartella vista con due nomi. Non è stato toccato niente.");
                }
                catch (Exception ex)
                {
                    return finish("ERRORE", "Errore", "Impossibile scrivere nella destinazione " + dests[i] + ": " + ex.Message);
                }
            }

            if (job.SpeedMode == "DAMAGED")
                return ExecuteDamaged(job, plan, overwrite, reportFile, damagedRegistryPath, cb, log, finish);

            return ExecuteStandard(job, plan, dests, overwrite, move, verify, cb, log, finish);
        }

        private TransferResult ExecuteDamaged(
            TransferJob job,
            TransferPlan plan,
            bool overwrite,
            string reportFile,
            string damagedRegistryPath,
            TransferCallbacks cb,
            Action<string> log,
            Func<string, string, string, TransferResult> finish)
        {
            ProgressTracker prog = new ProgressTracker();
            FragileEngine fragile = new FragileEngine(
                plan, overwrite, job.Riprova, damagedRegistryPath, prog, _pauseGate,
                (v, copied, status, note) =>
                {
                    if (cb != null && cb.OnFileUpdate != null)
                        cb.OnFileUpdate(v, copied, status, v.Checksum ?? "", note ?? "");
                });

            long totalBytes = plan.Peso(FileState.Nuovo) + (overwrite ? plan.Peso(FileState.Diverso) : 0);
            fragile.Start();
            DateTime lastSample = DateTime.UtcNow;
            long lastBytes = 0;

            while (!fragile.Finished)
            {
                Thread.Sleep(150);
                if (_cancelRequested) prog.Annulla = true;
                fragile.CheckWatchdog();

                long cur = fragile.BytesDone;
                Interlocked.Exchange(ref _bytesDone, cur);
                DateTime now = DateTime.UtcNow;
                double dt = (now - lastSample).TotalSeconds;
                if (dt >= 0.25)
                {
                    double bps = (cur - lastBytes) / dt;
                    lastBytes = cur;
                    lastSample = now;
                    int stall = (int)fragile.StalledSeconds;
                    string curName = prog.Corrente;
                    if (stall >= 4) curName += " (disco fermo da " + stall + " s)";
                    if (cb != null && cb.OnProgress != null) cb.OnProgress(cur, totalBytes, bps, curName);
                }
            }

            List<PlanEntry> broken = new List<PlanEntry>();
            List<PlanEntry> otherErrs = new List<PlanEntry>();
            int copiedCount = 0;
            for (int i = 0; i < plan.Voci.Count; i++)
            {
                PlanEntry v = plan.Voci[i];
                if (v.Rotto) broken.Add(v);
                else if (!v.Ok && !string.IsNullOrEmpty(v.Nota)) otherErrs.Add(v);
                else if (v.Ok && v.Stato != FileState.Uguale) copiedCount++;
            }

            List<string> dirErrs = new List<string>();
            List<string> severeErrs = new List<string>();
            for (int i = 0; i < plan.Errori.Count; i++)
            {
                if (plan.Errori[i].StartsWith("Cartella non leggibile")) dirErrs.Add(plan.Errori[i]);
                else severeErrs.Add(plan.Errori[i]);
            }

            for (int i = 0; i < broken.Count; i++) log("ILLEGGIBILE  " + broken[i].Rel + ": " + broken[i].Nota);
            for (int i = 0; i < otherErrs.Count; i++) log("NO  " + otherErrs[i].Rel + ": " + otherErrs[i].Nota);
            for (int i = 0; i < plan.Errori.Count; i++) log("NO  " + plan.Errori[i]);

            string recNote = "";
            if ((broken.Count + dirErrs.Count) > 0 && !string.IsNullOrEmpty(reportFile))
            {
                string dir = Path.GetDirectoryName(reportFile);
                string leaf = Path.GetFileName(reportFile);
                string recName = leaf.StartsWith("resoconto", StringComparison.OrdinalIgnoreCase)
                    ? "file_da_recuperare" + leaf.Substring("resoconto".Length)
                    : leaf + ".da_recuperare.txt";
                string recPath = Path.Combine(dir, recName);
                List<string> rl = new List<string>();
                rl.Add("Da recuperare, dal disco danneggiato: " + job.SourcePath);
                rl.Add("");
                for (int i = 0; i < broken.Count; i++)
                    rl.Add(broken[i].Rel + "    (" + NativeStorage.FormatSize(broken[i].Len) + ", " + broken[i].Nota + ")");
                for (int i = 0; i < dirErrs.Count; i++)
                    rl.Add(dirErrs[i] + "  - non so quali file contenga");
                rl.Add("");
                try
                {
                    File.AppendAllText(recPath, string.Join("\r\n", rl.ToArray()) + "\r\n", new UTF8Encoding(true));
                    recNote = " Elenco: " + recName + ".";
                }
                catch { }
            }

            int sameCount = plan.Conta(FileState.Uguale);
            int diffLeft = overwrite ? 0 : plan.Conta(FileState.Diverso);
            string summary = copiedCount + " copiati"
                + (sameCount > 0 ? ", " + sameCount + " già presenti" : "")
                + (broken.Count > 0 ? ", " + broken.Count + (broken.Count == 1 ? " illeggibile" : " illeggibili") : "")
                + (dirErrs.Count > 0 ? ", cartelle illeggibili: " + dirErrs.Count : "");

            TransferResult r;
            if (fragile.Outcome == "ANNULLATO") r = finish("ANNULLATO", "Interrotto", "Interrotto: " + summary + ". Premi Avvia coda per riprendere." + recNote);
            else if (fragile.Outcome == "SCOLLEGATO") r = finish("SCOLLEGATO", "Interrotto: scollegato", "Un disco non risponde più: " + summary + ". Ricollega e premi Avvia coda: i file illeggibili verranno saltati." + recNote);
            else if (fragile.Outcome == "BLOCCATO") r = finish("SCOLLEGATO", "Interrotto: disco bloccato", "Il disco si è bloccato: " + summary + ". Stacca, ricollega e premi Avvia coda: quel file verrà saltato." + recNote);
            else if (fragile.Outcome == "PIENO") r = finish("ERRORE", "Errore: spazio", "Destinazione piena: " + summary + "." + recNote);
            else if (fragile.Outcome == "ERRORE") r = finish("ERRORE", "Errore", "Errore: " + fragile.Message + " (" + summary + ")." + recNote);
            else if (otherErrs.Count + severeErrs.Count > 0) r = finish("ERRORE", "Errore: " + (otherErrs.Count + severeErrs.Count) + " file", summary + ", " + (otherErrs.Count + severeErrs.Count) + " con errori." + recNote);
            else if (broken.Count + dirErrs.Count > 0) r = finish("AVVISI", "Completato, illeggibili: " + (broken.Count + dirErrs.Count), summary + "." + recNote);
            else if (diffLeft > 0) r = finish("AVVISI", "Completato, " + diffLeft + " lasciati", summary + ". " + diffLeft + " file diversi lasciati intatti." + recNote);
            else r = finish("OK", "Completato", summary + ".");

            r.CopiedCount = copiedCount;
            r.SkippedSameCount = sameCount;
            r.SkippedDiffCount = diffLeft;
            r.BrokenCount = broken.Count;
            r.ErrorCount = otherErrs.Count + severeErrs.Count;
            return r;
        }

        private TransferResult ExecuteStandard(
            TransferJob job,
            TransferPlan plan,
            List<string> dests,
            bool overwrite,
            bool move,
            bool verify,
            TransferCallbacks cb,
            Action<string> log,
            Func<string, string, string, TransferResult> finish)
        {
            // Crea cartelle in tutte le destinazioni
            for (int d = 0; d < dests.Count; d++)
            {
                for (int i = 0; i < plan.Cartelle.Count; i++)
                {
                    try { Directory.CreateDirectory(NativeStorage.LongPath(NativeStorage.CombinePath(dests[d], plan.Cartelle[i]))); }
                    catch (Exception ex) { return finish("ERRORE", "Errore", "Impossibile creare cartella in " + dests[d] + ": " + ex.Message); }
                }
            }

            List<PlanEntry> toCopy = new List<PlanEntry>();
            int sameCount = 0;
            int diffSkipped = 0;
            long totalWorkBytes = 0;

            for (int i = 0; i < plan.Voci.Count; i++)
            {
                PlanEntry v = plan.Voci[i];
                if (v.Stato == FileState.Uguale && dests.Count == 1)
                {
                    v.Ok = true;
                    sameCount++;
                    if (cb != null && cb.OnFileUpdate != null) cb.OnFileUpdate(v, v.Len, "Già presente", "", "");
                }
                else if (v.Stato == FileState.Diverso && !overwrite)
                {
                    diffSkipped++;
                    if (cb != null && cb.OnFileUpdate != null) cb.OnFileUpdate(v, 0, "Saltato", "", "Esiste già un file diverso");
                }
                else
                {
                    toCopy.Add(v);
                    totalWorkBytes += v.Len;
                }
            }

            int maxStreams = job.SpeedMode == "FAST" ? 4 : 1;
            int chunkSize = job.SpeedMode == "GENTLE" ? 262144 : (1 << 20);
            int gentleDelayMs = job.SpeedMode == "GENTLE" ? 12 : 0;

            volatile_holder errState = new volatile_holder();
            int copiedCount = 0;
            int verifiedCount = 0;
            int errorCount = 0;
            object statsLock = new object();
            string currentFileLabel = "";

            // Timer campionamento velocità
            CancellationTokenSource meterCts = new CancellationTokenSource();
            Task meterTask = Task.Run(() =>
            {
                DateTime lastT = DateTime.UtcNow;
                long lastB = 0;
                while (!meterCts.IsCancellationRequested)
                {
                    Thread.Sleep(250);
                    DateTime now = DateTime.UtcNow;
                    double dt = (now - lastT).TotalSeconds;
                    if (dt <= 0) continue;
                    long cur = BytesDone;
                    double bps = IsPaused ? 0 : Math.Max(0, (cur - lastB) / dt);
                    lastB = cur;
                    lastT = now;
                    string curF;
                    lock (statsLock) curF = currentFileLabel;
                    if (cb != null && cb.OnProgress != null) cb.OnProgress(cur, totalWorkBytes, bps, curF);
                }
            });

            try
            {
                SemaphoreSlim sem = new SemaphoreSlim(maxStreams, maxStreams);
                List<Task> tasks = new List<Task>();

                for (int idx = 0; idx < toCopy.Count; idx++)
                {
                    if (_cancelRequested || errState.FatalDisconnected) break;
                    PlanEntry entry = toCopy[idx];
                    sem.Wait();
                    if (_cancelRequested || errState.FatalDisconnected) { sem.Release(); break; }

                    Task t = Task.Run(() =>
                    {
                        try
                        {
                            lock (statsLock) currentFileLabel = entry.Rel;
                            CopySingleFile(entry, job, plan, dests, overwrite, verify, chunkSize, gentleDelayMs, cb, errState);
                            lock (statsLock)
                            {
                                if (entry.Ok)
                                {
                                    copiedCount++;
                                    if (verify) verifiedCount++;
                                }
                                else if (!_cancelRequested && !errState.FatalDisconnected)
                                {
                                    errorCount++;
                                    log("ERRORE  " + entry.Rel + ": " + (entry.Nota ?? "errore sconosciuto"));
                                }
                            }
                        }
                        finally { sem.Release(); }
                    });
                    tasks.Add(t);
                }

                Task.WaitAll(tasks.ToArray());
            }
            finally
            {
                meterCts.Cancel();
                try { meterTask.Wait(1000); } catch { }
                meterCts.Dispose();
            }

            if (cb != null && cb.OnProgress != null)
                cb.OnProgress(BytesDone, totalWorkBytes, 0, "");

            if (_cancelRequested)
                return finish("ANNULLATO", "Interrotto", "Interrotto (" + copiedCount + " copiati). I file grandi interrotti riprenderanno da dove erano rimasti.");

            if (errState.FatalDisconnected)
                return finish("SCOLLEGATO", "Interrotto: scollegato", "Disco o rete non più raggiungibili. Ricollega e premi Avvia coda per riprendere.");

            // Ripristina date delle cartelle
            for (int d = 0; d < dests.Count; d++)
            {
                for (int i = 0; i < plan.Cartelle.Count; i++)
                {
                    try
                    {
                        DirectoryInfo s = new DirectoryInfo(NativeStorage.LongPath(NativeStorage.CombinePath(plan.Src, plan.Cartelle[i])));
                        DirectoryInfo dstD = new DirectoryInfo(NativeStorage.LongPath(NativeStorage.CombinePath(dests[d], plan.Cartelle[i])));
                        dstD.CreationTimeUtc = s.CreationTimeUtc;
                        dstD.LastWriteTimeUtc = s.LastWriteTimeUtc;
                    }
                    catch { }
                }
            }

            // Salva elenco checksum se richiesto
            string manifestPath = null;
            if (job.SaveChecksums && copiedCount > 0)
            {
                List<KeyValuePair<string, string>> manifestEntries = new List<KeyValuePair<string, string>>();
                for (int i = 0; i < plan.Voci.Count; i++)
                {
                    PlanEntry v = plan.Voci[i];
                    if (v.Ok && !string.IsNullOrEmpty(v.Checksum))
                        manifestEntries.Add(new KeyValuePair<string, string>(v.Rel, v.Checksum));
                }
                if (manifestEntries.Count > 0)
                {
                    string mfName = "checksums_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + HashFactory.Extension(job.HashMode);
                    for (int d = 0; d < dests.Count; d++)
                    {
                        try
                        {
                            string mp = NativeStorage.CombinePath(dests[d], mfName);
                            ChecksumManifest.WriteManifest(mp, job.HashMode, manifestEntries);
                            if (manifestPath == null) manifestPath = mp;
                        }
                        catch (Exception ex) { log("Avviso checksum manifest: " + ex.Message); }
                    }
                    if (manifestPath != null) log("Elenco checksum salvato: " + mfName);
                }
            }

            if (plan.FileEsclusi + plan.CartelleEscluse > 0)
                log("ESCLUSI (" + string.Join("; ", job.Escludi.ToArray()) + "): " + plan.FileEsclusi + " file e " + plan.CartelleEscluse + " cartelle.");
            if (plan.Collegamenti > 0)
                log("Nota: " + plan.Collegamenti + " collegamenti simbolici non sono stati seguiti.");

            int totalPlanErrors = errorCount + plan.Errori.Count;
            if (totalPlanErrors > 0)
            {
                for (int i = 0; i < plan.Errori.Count; i++) log("ERRORE  " + plan.Errori[i]);
                string msg = copiedCount + " copiati, " + totalPlanErrors + " con errori." + (move ? " SPOSTA bloccato: nessun originale è stato tolto." : "");
                TransferResult errRes = finish("ERRORE", "Errore: " + totalPlanErrors + " file", msg);
                errRes.CopiedCount = copiedCount;
                errRes.VerifiedCount = verifiedCount;
                errRes.SkippedSameCount = sameCount;
                errRes.SkippedDiffCount = diffSkipped;
                errRes.ErrorCount = totalPlanErrors;
                errRes.ChecksumManifestPath = manifestPath;
                return errRes;
            }

            // SPOSTA sicuro: solo se 0 errori e verifica riuscita su tutti i file attesi!
            int removedOrig = 0;
            List<string> notRemoved = new List<string>();
            if (move)
            {
                // Prima di toccare gli originali: ogni copia che c'era già, in QUALSIASI destinazione (accettata solo per
                // dimensione e data, quindi non riscritta né verificata in questo giro), va confrontata via hash con l'originale.
                for (int i = 0; i < plan.Voci.Count; i++)
                {
                    if (_cancelRequested) break;
                    PlanEntry v = plan.Voci[i];
                    if (!v.Ok) continue;

                    List<string> preesistenti = new List<string>();
                    if (v.Stato == FileState.Uguale && dests.Count == 1) preesistenti.Add(dests[0]);
                    if (v.GiaPresentiIn != null) preesistenti.AddRange(v.GiaPresentiIn);
                    if (preesistenti.Count == 0) continue;

                    string sFull = NativeStorage.CombinePath(plan.Src, v.Rel);
                    string problema = null;
                    try
                    {
                        string hs = HashFactory.ComputeFileHex(sFull, job.HashMode, -1, () => _cancelRequested, null);
                        for (int d = 0; d < preesistenti.Count && problema == null; d++)
                        {
                            string dFull = NativeStorage.CombinePath(preesistenti[d], v.Rel);
                            string hd = HashFactory.ComputeFileHex(dFull, job.HashMode, -1, () => _cancelRequested, null);
                            if (hs == null || hd == null) problema = "verifica interrotta";
                            else if (!string.Equals(hs, hd, StringComparison.OrdinalIgnoreCase)) problema = "contenuto diverso dall'originale in " + preesistenti[d];
                            else if (NativeStorage.IsSameFile(sFull, dFull)) problema = "è lo stesso file dell'originale in " + preesistenti[d];
                        }
                    }
                    catch (Exception ex) { problema = ex.Message; }

                    if (_cancelRequested) break;
                    if (problema != null)
                    {
                        v.Ok = false;
                        v.Nota = "verifica pre-rimozione fallita su file già presente: " + problema;
                        totalPlanErrors++;
                        log("ERRORE  " + v.Rel + ": " + v.Nota);
                        if (cb != null && cb.OnFileUpdate != null) cb.OnFileUpdate(v, 0, "Errore", "", v.Nota);
                    }
                }

                if (_cancelRequested)
                    return finish("ANNULLATO", "Interrotto", "Interrotto durante la verifica finale (" + copiedCount + " copiati): nessun originale è stato tolto.");

                if (totalPlanErrors > 0)
                {
                    TransferResult failMove = finish("ERRORE", "Errore: verifica SPOSTA", "Verifica fallita su un file già presente: nessun originale è stato tolto.");
                    failMove.ErrorCount = totalPlanErrors;
                    return failMove;
                }

                removedOrig = DeleteOriginalsSafe(plan, dests, notRemoved);
                for (int i = 0; i < notRemoved.Count; i++) log("ORIGINALE NON TOLTO  " + notRemoved[i]);
            }

            string desc = copiedCount + " copiati"
                + (verify && copiedCount > 0 ? " e verificati (" + HashFactory.Label(job.HashMode) + ")" : "")
                + (sameCount > 0 ? ", " + sameCount + " già presenti" : "")
                + (dests.Count > 1 ? " su " + dests.Count + " destinazioni" : "")
                + (move ? ", " + removedOrig + " originali tolti" : "");

            TransferResult okRes;
            if (notRemoved.Count > 0)
                okRes = finish("AVVISI", "Completato, " + notRemoved.Count + " originali restati", desc + ". " + notRemoved.Count + " originali non rimossi.");
            else if (diffSkipped > 0)
                okRes = finish("AVVISI", "Completato, " + diffSkipped + " lasciati", desc + ". " + diffSkipped + " file diversi lasciati intatti.");
            else
                okRes = finish("OK", verify ? "Verificato" : "Completato", desc + ".");

            okRes.CopiedCount = copiedCount;
            okRes.VerifiedCount = verifiedCount;
            okRes.SkippedSameCount = sameCount;
            okRes.SkippedDiffCount = diffSkipped;
            okRes.ChecksumManifestPath = manifestPath;
            return okRes;
        }

        private sealed class volatile_holder
        {
            public volatile bool FatalDisconnected;
        }

        private void CopySingleFile(
            PlanEntry entry,
            TransferJob job,
            TransferPlan plan,
            List<string> dests,
            bool overwrite,
            bool verify,
            int chunkSize,
            int gentleDelayMs,
            TransferCallbacks cb,
            volatile_holder errState)
        {
            string srcFull = NativeStorage.CombinePath(plan.Src, entry.Rel);
            string srcLong = NativeStorage.LongPath(srcFull);
            string[] finalPaths = new string[dests.Count];
            string[] partPaths = new string[dests.Count];
            string[] metaPaths = new string[dests.Count];
            FileStream[] outStreams = new FileStream[dests.Count];

            for (int d = 0; d < dests.Count; d++)
            {
                finalPaths[d] = NativeStorage.CombinePath(dests[d], entry.Rel);
                partPaths[d] = NativeStorage.GetPartFilePath(finalPaths[d]);
                metaPaths[d] = NativeStorage.GetResumeMetaPath(finalPaths[d]);
            }

            Action<long, string, string, string> notify = (copied, status, hash, note) =>
            {
                if (cb != null && cb.OnFileUpdate != null) cb.OnFileUpdate(entry, copied, status, hash ?? "", note ?? "");
            };

            notify(0, "In copia", "", "");

            try
            {
                FileInfo srcInfo = new FileInfo(srcLong);
                if (!srcInfo.Exists)
                {
                    entry.Nota = "l'originale non c'è più o non si legge";
                    notify(0, "Errore", "", entry.Nota);
                    return;
                }
                if (srcInfo.Length != entry.Len || srcInfo.LastWriteTimeUtc != entry.Mt)
                {
                    entry.Nota = "l'originale è cambiato durante la copia";
                    notify(0, "Errore", "", entry.Nota);
                    return;
                }

                // Verifica che nessuna destinazione sia lo stesso file fisico
                for (int d = 0; d < dests.Count; d++)
                {
                    if (File.Exists(NativeStorage.LongPath(finalPaths[d])) && NativeStorage.IsSameFile(srcFull, finalPaths[d]))
                    {
                        entry.Nota = "origine e destinazione sono lo stesso file";
                        notify(0, "Errore", "", entry.Nota);
                        return;
                    }
                    if (Directory.Exists(NativeStorage.LongPath(finalPaths[d])))
                    {
                        entry.Nota = "a destinazione esiste una cartella con questo nome";
                        notify(0, "Errore", "", entry.Nota);
                        return;
                    }
                }

                // Se multi-destinazione, salta le singole destinazioni dove il file finale e' gia' identico (stessa dim + data)
                List<string> activeDests = new List<string>();
                for (int d = 0; d < dests.Count; d++)
                {
                    string fLong = NativeStorage.LongPath(finalPaths[d]);
                    if (dests.Count > 1 && File.Exists(fLong))
                    {
                        FileInfo dfi = new FileInfo(fLong);
                        if (dfi.Length == entry.Len && NativeStorage.DateMatches(dfi.LastWriteTimeUtc, entry.Mt))
                        {
                            // Accettato senza riscriverlo: SPOSTA lo confronterà via hash prima di togliere l'originale.
                            if (entry.GiaPresentiIn == null) entry.GiaPresentiIn = new List<string>();
                            entry.GiaPresentiIn.Add(dests[d]);
                            continue;
                        }
                    }
                    activeDests.Add(dests[d]);
                }

                if (activeDests.Count == 0)
                {
                    entry.Ok = true;
                    entry.Nota = null;
                    notify(entry.Len, "Già presente", "", "");
                    return;
                }

                if (activeDests.Count != dests.Count)
                {
                    finalPaths = new string[activeDests.Count];
                    partPaths = new string[activeDests.Count];
                    metaPaths = new string[activeDests.Count];
                    outStreams = new FileStream[activeDests.Count];
                    for (int d = 0; d < activeDests.Count; d++)
                    {
                        finalPaths[d] = NativeStorage.CombinePath(activeDests[d], entry.Rel);
                        partPaths[d] = NativeStorage.GetPartFilePath(finalPaths[d]);
                        metaPaths[d] = NativeStorage.GetResumeMetaPath(finalPaths[d]);
                    }
                }

                FileAttributes srcAttr = srcInfo.Attributes;
                DateTime srcCreated = srcInfo.CreationTimeUtc;
                string metaContent = entry.Len + "|" + entry.Mt.Ticks + "|" + HashFactory.Label(job.HashMode);

                // Controlla se si può riprendere da un .trasf.part valido (per tutte le destinazioni attive allineate)
                long resumeOffset = 0;
                if (entry.Len > 0)
                {
                    bool canResumeAll = true;
                    long commonPartLen = -1;
                    for (int d = 0; d < activeDests.Count; d++)
                    {
                        long pLen;
                        if (!NativeStorage.HasValidResumePart(finalPaths[d], entry.Len, entry.Mt, out pLen))
                        {
                            canResumeAll = false;
                            break;
                        }
                        if (commonPartLen < 0) commonPartLen = pLen;
                        else if (commonPartLen != pLen) { canResumeAll = false; break; }
                    }
                    if (canResumeAll && commonPartLen > 0 && commonPartLen <= entry.Len)
                        resumeOffset = commonPartLen;
                }

                string srcHashHex;
                byte[] buf = new byte[chunkSize];
                long copiedForFile = 0;

                using (FileStream srcStream = new FileStream(srcLong, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, FileOptions.SequentialScan))
                {
                    IStreamingHasher srcHasher = HashFactory.Create(job.HashMode);
                    try
                    {
                        // Se abbiamo un .trasf.part riprendibile, controlliamo i byte già scritti e alimentiamo l'hasher sorgente!
                        if (resumeOffset > 0)
                        {
                            bool prefixOk = VerifyExistingPrefixAndFeedHash(srcStream, partPaths, resumeOffset, srcHasher, buf);
                            if (prefixOk)
                            {
                                copiedForFile = resumeOffset;
                                Interlocked.Add(ref _bytesDone, resumeOffset);
                                Interlocked.Add(ref _bytesResumed, resumeOffset);
                                notify(copiedForFile, "Ripreso", "", "Ripreso da " + NativeStorage.FormatSize(resumeOffset));
                            }
                            else
                            {
                                // Prefisso alterato: azzera hasher e riparti pulito da 0 senza duplicare il codice
                                resumeOffset = 0;
                                srcStream.Seek(0, SeekOrigin.Begin);
                                srcHasher.Dispose();
                                srcHasher = HashFactory.Create(job.HashMode);
                            }
                        }

                        // Apri gli stream destinazione (.trasf.part)
                        for (int d = 0; d < activeDests.Count; d++)
                        {
                            string partLong = NativeStorage.LongPath(partPaths[d]);
                            string metaLong = NativeStorage.LongPath(metaPaths[d]);
                            string parent = Path.GetDirectoryName(partPaths[d]);
                            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(NativeStorage.LongPath(parent));

                            if (resumeOffset > 0)
                            {
                                outStreams[d] = new FileStream(partLong, FileMode.Open, FileAccess.Write, FileShare.None, 65536);
                                outStreams[d].Seek(resumeOffset, SeekOrigin.Begin);
                            }
                            else
                            {
                                TryDeleteFile(partLong);
                                File.WriteAllText(metaLong, metaContent, Encoding.UTF8);
                                outStreams[d] = new FileStream(partLong, FileMode.Create, FileAccess.Write, FileShare.None, 65536);
                            }
                        }

                        // Loop di copia a blocchi (1 lettura sorgente → N destinazioni + hash al volo)
                        while (copiedForFile < entry.Len)
                        {
                            if (_cancelRequested) break;
                            _pauseGate.Wait();
                            if (_cancelRequested) break;

                            int n = srcStream.Read(buf, 0, buf.Length);
                            if (n <= 0) break;

                            srcHasher.Update(buf, 0, n);
                            for (int d = 0; d < activeDests.Count; d++) outStreams[d].Write(buf, 0, n);

                            copiedForFile += n;
                            Interlocked.Add(ref _bytesDone, n);
                            notify(copiedForFile, "In copia", "", "");
                            if (gentleDelayMs > 0) Thread.Sleep(gentleDelayMs);
                        }

                        for (int d = 0; d < activeDests.Count; d++)
                        {
                            if (outStreams[d] != null)
                            {
                                outStreams[d].Flush(true);
                                outStreams[d].Dispose();
                                outStreams[d] = null;
                            }
                        }

                        if (_cancelRequested)
                        {
                            if (entry.Len < 262144 || copiedForFile == 0)
                            {
                                for (int d = 0; d < activeDests.Count; d++)
                                {
                                    TryDeleteFile(NativeStorage.LongPath(partPaths[d]));
                                    TryDeleteFile(NativeStorage.LongPath(metaPaths[d]));
                                }
                            }
                            notify(copiedForFile, "Interrotto", "", "Pronto per ripresa");
                            return;
                        }

                        if (copiedForFile != entry.Len)
                        {
                            entry.Nota = "dimensione letta diversa dal previsto";
                            CleanupParts(partPaths, metaPaths);
                            notify(0, "Errore", "", entry.Nota);
                            return;
                        }

                        srcHashHex = srcHasher.FinalizeHex();
                    }
                    finally
                    {
                        if (srcHasher != null) srcHasher.Dispose();
                    }
                }

                FinalizeAndVerify(entry, job, srcFull, finalPaths, partPaths, metaPaths, srcAttr, srcCreated, overwrite, verify, srcHashHex, notify);
            }
            catch (Exception ex)
            {
                for (int d = 0; d < outStreams.Length; d++)
                {
                    if (outStreams[d] != null) { try { outStreams[d].Dispose(); } catch { } outStreams[d] = null; }
                }
                if (_cancelRequested) return;
                bool srcOk = NativeStorage.DirectoryExists(plan.Src);
                bool dstOk = true;
                for (int d = 0; d < dests.Count; d++) if (!NativeStorage.DirectoryExists(dests[d])) dstOk = false;
                if (!srcOk || !dstOk)
                {
                    errState.FatalDisconnected = true;
                    entry.Nota = "disco o rete scollegati";
                    notify(0, "Errore", "", entry.Nota);
                    return;
                }
                CleanupParts(partPaths, metaPaths);
                entry.Nota = ex.Message;
                notify(0, "Errore", "", entry.Nota);
            }
        }

        private void FinalizeAndVerify(
            PlanEntry entry,
            TransferJob job,
            string srcFull,
            string[] finalPaths,
            string[] partPaths,
            string[] metaPaths,
            FileAttributes srcAttr,
            DateTime srcCreated,
            bool overwrite,
            bool verify,
            string srcHashHex,
            Action<long, string, string, string> notify)
        {
            // Controlla che l'originale non sia cambiato mentre lo copiavamo
            FileInfo srcCheck = new FileInfo(NativeStorage.LongPath(srcFull));
            if (!srcCheck.Exists || srcCheck.Length != entry.Len || srcCheck.LastWriteTimeUtc != entry.Mt)
            {
                CleanupParts(partPaths, metaPaths);
                entry.Nota = "l'originale è cambiato durante la copia";
                notify(0, "Errore", "", entry.Nota);
                return;
            }

            if (verify)
            {
                notify(entry.Len, "Verifica", srcHashHex, "");
                for (int d = 0; d < partPaths.Length; d++)
                {
                    if (TestCorruptPartBeforeVerify != null)
                        TestCorruptPartBeforeVerify(entry.Rel, partPaths[d]);

                    string dstHash = HashFactory.ComputeFileHex(partPaths[d], job.HashMode, -1, () => _cancelRequested, null);
                    if (_cancelRequested) return;
                    if (dstHash == null || !string.Equals(dstHash, srcHashHex, StringComparison.OrdinalIgnoreCase))
                    {
                        CleanupParts(partPaths, metaPaths);
                        entry.Nota = "verifica " + HashFactory.Label(job.HashMode) + " fallita (copia corrotta, scartata)";
                        notify(0, "Errore", "", entry.Nota);
                        return;
                    }
                }
            }

            // Promozione atomica: il file prende il nome vero SOLO qui!
            FileAttributes keepAttr = srcAttr & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive);
            for (int d = 0; d < finalPaths.Length; d++)
            {
                string partLong = NativeStorage.LongPath(partPaths[d]);
                string finalLong = NativeStorage.LongPath(finalPaths[d]);
                File.SetCreationTimeUtc(partLong, srcCreated);
                File.SetLastWriteTimeUtc(partLong, entry.Mt);

                if (File.Exists(finalLong))
                {
                    if (!overwrite)
                    {
                        CleanupParts(partPaths, metaPaths);
                        entry.Nota = "file comparso a destinazione durante la copia";
                        notify(0, "Errore", "", entry.Nota);
                        return;
                    }
                    File.SetAttributes(finalLong, FileAttributes.Normal);
                }

                if (!NativeStorage.MoveFileExW(partLong, finalLong, overwrite ? 9u : 8u))
                {
                    int winErr = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    CleanupParts(partPaths, metaPaths);
                    entry.Nota = "impossibile rinominare il file definitivo (errore Windows " + winErr + ")";
                    notify(0, "Errore", "", entry.Nota);
                    return;
                }

                try { File.SetAttributes(finalLong, keepAttr == 0 ? FileAttributes.Normal : keepAttr); } catch { }
                TryDeleteFile(NativeStorage.LongPath(metaPaths[d]));
            }

            entry.Checksum = srcHashHex;
            entry.Ok = true;
            entry.Nota = null;
            notify(entry.Len, verify ? "Verificato" : "Copiato", srcHashHex, "");
        }

        private bool VerifyExistingPrefixAndFeedHash(FileStream srcStream, string[] partPaths, long prefixLen, IStreamingHasher srcHasher, byte[] buf)
        {
            FileStream[] pStreams = new FileStream[partPaths.Length];
            byte[] pBuf = new byte[buf.Length];
            try
            {
                for (int d = 0; d < partPaths.Length; d++)
                    pStreams[d] = new FileStream(NativeStorage.LongPath(partPaths[d]), FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);

                long remaining = prefixLen;
                while (remaining > 0)
                {
                    if (_cancelRequested) return false;
                    int want = remaining < buf.Length ? (int)remaining : buf.Length;
                    int ns = ReadFull(srcStream, buf, want);
                    if (ns != want) return false;

                    for (int d = 0; d < pStreams.Length; d++)
                    {
                        int np = ReadFull(pStreams[d], pBuf, want);
                        if (np != want) return false;
                        for (int i = 0; i < want; i++)
                            if (buf[i] != pBuf[i]) return false;
                    }
                    srcHasher.Update(buf, 0, want);
                    remaining -= want;
                }
                return true;
            }
            catch { return false; }
            finally
            {
                for (int d = 0; d < pStreams.Length; d++)
                    if (pStreams[d] != null) { try { pStreams[d].Dispose(); } catch { } }
            }
        }

        private static int ReadFull(FileStream fs, byte[] buf, int want)
        {
            int total = 0;
            while (total < want)
            {
                int n = fs.Read(buf, total, want - total);
                if (n <= 0) break;
                total += n;
            }
            return total;
        }

        private int DeleteOriginalsSafe(TransferPlan plan, List<string> dests, List<string> notRemoved)
        {
            int removed = 0;
            for (int i = 0; i < plan.Voci.Count; i++)
            {
                if (_cancelRequested) return removed;
                PlanEntry v = plan.Voci[i];
                if (!v.Ok) continue;

                string srcPath = NativeStorage.CombinePath(plan.Src, v.Rel);
                try
                {
                    bool allDestsOk = true;
                    for (int d = 0; d < dests.Count; d++)
                    {
                        FileInfo fd = new FileInfo(NativeStorage.LongPath(NativeStorage.CombinePath(dests[d], v.Rel)));
                        if (!fd.Exists || fd.Length != v.Len) { allDestsOk = false; break; }
                    }
                    if (!allDestsOk) { notRemoved.Add(v.Rel + ": la copia non è più raggiungibile"); continue; }

                    FileInfo fs = new FileInfo(NativeStorage.LongPath(srcPath));
                    if (!fs.Exists || fs.Length != v.Len || fs.LastWriteTimeUtc != v.Mt)
                    {
                        notRemoved.Add(v.Rel + ": l'originale è cambiato dopo il controllo");
                        continue;
                    }
                    if ((fs.Attributes & FileAttributes.ReadOnly) != 0) fs.Attributes &= ~FileAttributes.ReadOnly;
                    fs.Delete();
                    removed++;
                }
                catch (Exception ex) { notRemoved.Add(v.Rel + ": " + ex.Message); }
            }

            if (!plan.SoloFile)
            {
                List<string> dirs = new List<string>(plan.Cartelle);
                dirs.Sort((a, b) => b.Length.CompareTo(a.Length));
                for (int i = 0; i < dirs.Count; i++)
                {
                    if (_cancelRequested) return removed;
                    try
                    {
                        DirectoryInfo srcDir = new DirectoryInfo(NativeStorage.LongPath(NativeStorage.CombinePath(plan.Src, dirs[i])));
                        if (!srcDir.Exists || !Directory.Exists(NativeStorage.LongPath(NativeStorage.CombinePath(dests[0], dirs[i])))) continue;
                        bool empty = true;
                        foreach (FileSystemInfo f in srcDir.EnumerateFileSystemInfos()) { empty = false; break; }
                        if (!empty) continue;
                        if ((srcDir.Attributes & FileAttributes.ReadOnly) != 0) srcDir.Attributes &= ~FileAttributes.ReadOnly;
                        srcDir.Delete(false); // mai ricorsivo
                    }
                    catch { }
                }
            }
            return removed;
        }

        private static void CleanupParts(string[] partPaths, string[] metaPaths)
        {
            for (int i = 0; i < partPaths.Length; i++)
            {
                TryDeleteFile(NativeStorage.LongPath(partPaths[i]));
                TryDeleteFile(NativeStorage.LongPath(metaPaths[i]));
            }
        }

        private static void TryDeleteFile(string longPath)
        {
            try
            {
                if (File.Exists(longPath))
                {
                    File.SetAttributes(longPath, FileAttributes.Normal);
                    File.Delete(longPath);
                }
            }
            catch { }
        }
    }
}
