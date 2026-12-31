using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TrasferisciOvunque
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Abilita il supporto nativo ai percorsi lunghi \\?\ in .NET Framework 4.8 standalone (senza .exe.config).
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);

            try
            {
                string demoDir = null;
                string selfTestDir = null;
                string selfTestUiDir = null;
                string selfTestUiManyDir = null;
                string selfTestUiErrDir = null;
                if (args != null)
                {
                    for (int i = 0; i < args.Length - 1; i++)
                    {
                        if (string.Equals(args[i], "--render-demo", StringComparison.OrdinalIgnoreCase))
                            demoDir = args[i + 1];
                        else if (string.Equals(args[i], "--self-test", StringComparison.OrdinalIgnoreCase))
                            selfTestDir = args[i + 1];
                        else if (string.Equals(args[i], "--self-test-ui", StringComparison.OrdinalIgnoreCase))
                            selfTestUiDir = args[i + 1];
                        else if (string.Equals(args[i], "--self-test-ui-many", StringComparison.OrdinalIgnoreCase))
                            selfTestUiManyDir = args[i + 1];
                        else if (string.Equals(args[i], "--self-test-ui-errore", StringComparison.OrdinalIgnoreCase))
                            selfTestUiErrDir = args[i + 1];
                    }
                }

                // Auto-collaudo completo eseguito DENTRO il processo .exe standalone (verifica motore + percorsi >260 char senza PowerShell!)
                if (!string.IsNullOrEmpty(selfTestDir))
                {
                    return RunStandaloneSelfTest(selfTestDir);
                }

                // Auto-collaudo della finestra vera, tenuta fuori schermo: Interrompi a metà copia, poi Avvia coda.
                if (!string.IsNullOrEmpty(selfTestUiDir))
                {
                    return RunUiSelfTest(selfTestUiDir);
                }

                // Auto-collaudo della finestra vera con tantissimi file: la finestra non deve restare bloccata.
                if (!string.IsNullOrEmpty(selfTestUiManyDir))
                {
                    return RunUiManyFilesSelfTest(selfTestUiManyDir);
                }

                // Auto-collaudo della finestra vera con un errore imprevisto: il programma non deve chiudersi.
                if (!string.IsNullOrEmpty(selfTestUiErrDir))
                {
                    return RunUiUnexpectedErrorSelfTest(selfTestUiErrDir);
                }

                Application app = new Application();
                InstallSafetyNet(app);
                Window win = LoadMainWindow();
                ApplyWindowIcon(win);

                bool isDemo = !string.IsNullOrEmpty(demoDir);
                MainWindowController ctrl = new MainWindowController(win, args, isDemo);

                if (isDemo)
                {
                    win.ShowInTaskbar = false;
                    win.WindowStartupLocation = WindowStartupLocation.Manual;
                    win.Left = -2400;
                    win.Top = -2400;
                    win.ContentRendered += (s, e) =>
                    {
                        try
                        {
                            ctrl.PopulateDemoForScreenshots();
                            ctrl.SelectMainTabForScreenshot("TRANSFERS");
                        }
                        catch (Exception ex)
                        {
                            try { Directory.CreateDirectory(demoDir); File.WriteAllText(Path.Combine(demoDir, "render-err.txt"), ex.ToString()); } catch { }
                            win.Close();
                            return;
                        }
                        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                        int step = 0;
                        t.Tick += (ts, te) =>
                        {
                            try
                            {
                                Directory.CreateDirectory(demoDir);
                                if (step == 0)
                                {
                                    SaveWindowPng(win, Path.Combine(demoDir, "screenshot-finestra.png"));
                                    ctrl.SelectMainTabForScreenshot("NEW");
                                    step = 1;
                                }
                                else if (step == 1)
                                {
                                    SaveWindowPng(win, Path.Combine(demoDir, "screenshot-nuovo.png"));
                                    ctrl.SelectMainTabForScreenshot("DISKS");
                                    step = 2;
                                }
                                else
                                {
                                    t.Stop();
                                    SaveWindowPng(win, Path.Combine(demoDir, "screenshot-dischi.png"));
                                    win.Close();
                                }
                            }
                            catch (Exception ex)
                            {
                                t.Stop();
                                try { Directory.CreateDirectory(demoDir); File.WriteAllText(Path.Combine(demoDir, "render-err.txt"), ex.ToString()); } catch { }
                                win.Close();
                            }
                        };
                        t.Start();
                    };
                }

                app.Run(win);
                return 0;
            }
            catch (Exception ex)
            {
                Dialogs.ShowAlert(null, "Errore avvio Trasferisci Ovunque", ex.Message, "ERROR");
                return 1;
            }
        }

        private static bool _avvisoErroreAperto;
        private static DateTime _ultimoAvvisoErrore = DateTime.MinValue;

        // Rete di sicurezza generale: un errore imprevisto dentro la finestra (per esempio un aggiornamento dello schermo
        // che va storto) non deve chiudere il programma a metà di una copia. Il motore lavora su un altro thread e continua.
        // I dettagli finiscono in logs\errore_*.txt; l'avviso compare al massimo una volta al minuto.
        private static void InstallSafetyNet(Application app)
        {
            app.DispatcherUnhandledException += (s, e) =>
            {
                string dettagli = ErrorLog.Save("finestra", e.Exception);
                e.Handled = true;
                if (_avvisoErroreAperto || (DateTime.UtcNow - _ultimoAvvisoErrore).TotalSeconds < 60) return;
                _avvisoErroreAperto = true;
                _ultimoAvvisoErrore = DateTime.UtcNow;
                try
                {
                    Window owner = app.MainWindow != null && app.MainWindow.IsVisible ? app.MainWindow : null;
                    Dialogs.ShowAlert(owner, "Errore imprevisto",
                        "Qualcosa nella finestra non ha funzionato: " + e.Exception.Message
                        + "\n\nIl programma resta aperto e una copia in corso continua. Se la finestra si comporta in modo strano, aspetta la fine della copia e riaprila."
                        + (dettagli != null ? "\n\nDettagli salvati in:\n" + dettagli : ""), "ERROR");
                }
                catch { }
                finally { _avvisoErroreAperto = false; }
            };

            // Errori su altri thread: qui Windows chiude comunque il programma, ma almeno resta scritto il motivo.
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                ErrorLog.Save("programma (errore non recuperabile)", e.ExceptionObject as Exception);
            };

            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                ErrorLog.Save("attività in secondo piano", e.Exception);
                e.SetObserved();
            };
        }

        private static int RunStandaloneSelfTest(string rootDir)
        {
            string logPath = Path.Combine(rootDir, "selftest_result.txt");
            try
            {
                Directory.CreateDirectory(rootDir);

                // 1. Percorso lungo oltre 270 caratteri + copia verificata XXH64 + multi-destinazione con file preesistente
                string src = Path.Combine(rootDir, "src");
                string dst1 = Path.Combine(rootDir, "dst1");
                string dst2 = Path.Combine(rootDir, "dst2");
                string deepRel = @"cartella_livello_uno_molto_lunga_per_test_win32\sottocartella_livello_due_ancora_piu_lunga\sottocartella_livello_tre_oltre_260_caratteri_con_nome_esteso";
                string deepSrcDir = NativeStorage.CombinePath(src, deepRel);
                Directory.CreateDirectory(NativeStorage.LongPath(deepSrcDir));
                string deepFile = NativeStorage.CombinePath(deepSrcDir, "documento_verifica_percorso_lungo_standalone_v2.bin");
                byte[] payload = new byte[65536];
                new Random(123).NextBytes(payload);
                File.WriteAllBytes(NativeStorage.LongPath(deepFile), payload);

                // File gia' presente e uguale in dst1 (test bug multi-destinazione risolto!)
                string sharedSrc = Path.Combine(src, "comune.txt");
                File.WriteAllText(sharedSrc, "file-gia-in-dst1", Encoding.UTF8);
                Directory.CreateDirectory(dst1);
                string sharedDst1 = Path.Combine(dst1, "comune.txt");
                File.Copy(sharedSrc, sharedDst1, true);
                File.SetLastWriteTimeUtc(sharedDst1, File.GetLastWriteTimeUtc(sharedSrc));

                TransferJob job = new TransferJob();
                job.Kind = "Folder";
                job.SourcePath = src;
                job.DestPath = dst1;
                job.ExtraDestPaths.Add(dst2);
                job.OpMode = "COPY";
                job.SpeedMode = "FAST";
                job.VerifyHash = true;
                job.HashMode = HashKind.Xxh64;
                job.SaveChecksums = true;
                job.Conflitti = "LASCIA";

                TransferPlan plan = NativeStorage.AnalyzePlan(src, dst1, new string[] { dst2 }, null, null, null);
                TransferEngine eng = new TransferEngine();
                TransferResult res = eng.ExecuteJob(job, plan, Path.Combine(rootDir, "report.txt"), Path.Combine(rootDir, "danni.txt"), null);
                if (res.Esito != "OK") throw new Exception("Multi-dest + long path fallito: " + res.Esito + " - " + res.Testo);

                string out1 = NativeStorage.CombinePath(dst1, deepRel + "\\documento_verifica_percorso_lungo_standalone_v2.bin");
                string out2 = NativeStorage.CombinePath(dst2, deepRel + "\\documento_verifica_percorso_lungo_standalone_v2.bin");
                if (!File.Exists(NativeStorage.LongPath(out1)) || !File.Exists(NativeStorage.LongPath(out2)))
                    throw new Exception("File percorso lungo mancante in dst1 o dst2");
                if (!File.Exists(Path.Combine(dst2, "comune.txt")))
                    throw new Exception("comune.txt non copiato in dst2 durante multi-destinazione");

                // 2. Verifica manifest salvato
                if (string.IsNullOrEmpty(res.ChecksumManifestPath)) throw new Exception("Manifest checksum mancante");
                List<ChecksumRecord> ver = ChecksumManifest.VerifyManifest(res.ChecksumManifestPath, dst1, null, null, null);
                for (int i = 0; i < ver.Count; i++)
                    if (ver[i].Status != "OK") throw new Exception("Verifica manifest fallita su " + ver[i].RelPath + ": " + ver[i].Status);

                // 3. Persistenza config.json e queue.json atomica con MoveFileExW
                string cfgP = Path.Combine(rootDir, "config.json");
                AppConfig cfg = AppConfig.CreateDefault();
                cfg.ConfirmOnClose = true;
                StatePersistence.SaveConfig(cfgP, cfg);
                StatePersistence.SaveConfig(cfgP, cfg); // overwrite atomico!
                AppConfig cfg2 = StatePersistence.LoadConfig(cfgP);
                if (!cfg2.ConfirmOnClose) throw new Exception("ConfirmOnClose non salvato");

                File.WriteAllText(logPath, "SELFTEST_OK", Encoding.UTF8);
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(logPath, "SELFTEST_FAIL: " + ex.ToString(), Encoding.UTF8); } catch { }
                return 2;
            }
        }

        // Usa la finestra vera e gli stessi percorsi dei pulsanti: avvia la coda, preme Interrompi a metà di un file grande,
        // poi preme di nuovo Avvia coda. Il lavoro deve ripartire (riprendendo il file) e finire verificato.
        private static int RunUiSelfTest(string rootDir)
        {
            string logPath = Path.Combine(rootDir, "selftest_ui_result.txt");
            string esito = "SELFTEST_FAIL: non concluso";
            try
            {
                Directory.CreateDirectory(rootDir);
                string src = Path.Combine(rootDir, "src");
                string dst = Path.Combine(rootDir, "dst");
                Directory.CreateDirectory(src);
                byte[] payload = new byte[24 * 1024 * 1024];
                new Random(456).NextBytes(payload);
                File.WriteAllBytes(Path.Combine(src, "grande.bin"), payload);

                TransferJob job = new TransferJob();
                job.Kind = "Folder";
                job.SourcePath = src;
                job.DestPath = dst;
                job.OpMode = "COPY";
                job.SpeedMode = "GENTLE";
                job.VerifyHash = true;

                Dialogs.TestSummaryAnswer = true;
                Application app = new Application();
                Window win = LoadMainWindow();
                win.ShowInTaskbar = false;
                win.ShowActivated = false;
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.Left = -2400;
                win.Top = -2400;
                MainWindowController ctrl = new MainWindowController(win, new string[0], true);

                win.ContentRendered += (s, e) =>
                {
                    ctrl.SelfTestPrepare(job);
                    int fase = 0;
                    Task giro = null;
                    DateTime inizio = DateTime.UtcNow;
                    DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                    t.Tick += (ts, te) =>
                    {
                        try
                        {
                            if ((DateTime.UtcNow - inizio).TotalSeconds > 90)
                                throw new Exception("tempo scaduto alla fase " + fase);

                            if (fase == 0)
                            {
                                giro = ctrl.SelfTestStartQueue();
                                fase = 1;
                            }
                            else if (fase == 1)
                            {
                                if (giro.IsCompleted)
                                    throw new Exception("il lavoro è finito prima di poterlo interrompere (esito " + job.LastOutcome + ")");
                                if (ctrl.IsRunning && job.BytesDone > 0)
                                {
                                    ctrl.SelfTestInterrupt();
                                    fase = 2;
                                }
                            }
                            else if (fase == 2)
                            {
                                if (!giro.IsCompleted) return;
                                if (giro.IsFaulted) throw giro.Exception.GetBaseException();
                                if (job.LastOutcome != "ANNULLATO")
                                    throw new Exception("dopo Interrompi atteso ANNULLATO, ottenuto " + job.LastOutcome);
                                giro = ctrl.SelfTestStartQueue();
                                fase = 3;
                            }
                            else
                            {
                                if (!giro.IsCompleted) return;
                                if (giro.IsFaulted) throw giro.Exception.GetBaseException();
                                if (job.LastOutcome != "OK")
                                    throw new Exception("dopo Interrompi la coda non è ripartita: esito " + job.LastOutcome + " (" + job.SummaryText + ")");
                                byte[] copia = File.ReadAllBytes(Path.Combine(dst, "grande.bin"));
                                if (copia.Length != payload.Length) throw new Exception("copia con dimensione diversa");
                                for (int i = 0; i < copia.Length; i++)
                                    if (copia[i] != payload[i]) throw new Exception("copia diversa dall'originale al byte " + i);
                                esito = "SELFTEST_OK";
                                t.Stop();
                                win.Close();
                            }
                        }
                        catch (Exception ex)
                        {
                            esito = "SELFTEST_FAIL: " + ex.Message;
                            t.Stop();
                            win.Close();
                        }
                    };
                    t.Start();
                };

                app.Run(win);
            }
            catch (Exception ex)
            {
                esito = "SELFTEST_FAIL: " + ex.ToString();
            }
            try { File.WriteAllText(logPath, esito, Encoding.UTF8); } catch { }
            return esito == "SELFTEST_OK" ? 0 : 2;
        }

        // Finestra vera con tantissimi file già presenti a destinazione (il caso «riprendo una copia quasi finita»):
        // arrivano di colpo migliaia di aggiornamenti e la finestra non deve restare bloccata.
        // Misura la pausa più lunga del thread della finestra e controlla che il conteggio dei file sia giusto.
        private static int RunUiManyFilesSelfTest(string rootDir)
        {
            string logPath = Path.Combine(rootDir, "selftest_ui_molti_result.txt");
            string esito = "SELFTEST_FAIL: non concluso";
            const int SogliaBloccoMs = 2000;
            try
            {
                int n = 20000;
                int nEnv;
                if (int.TryParse(Environment.GetEnvironmentVariable("TRASF_PROVA_NUMERO_FILE"), out nEnv) && nEnv > 0) n = nEnv;

                Directory.CreateDirectory(rootDir);
                string src = Path.Combine(rootDir, "src");
                string dst = Path.Combine(rootDir, "dst");
                DateTime data = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
                byte[] vuoto = new byte[0];
                for (int i = 0; i < n; i++)
                {
                    string sub = "c" + (i / 1000).ToString("D3");
                    if (i % 1000 == 0)
                    {
                        Directory.CreateDirectory(Path.Combine(src, sub));
                        Directory.CreateDirectory(Path.Combine(dst, sub));
                    }
                    string nome = Path.Combine(sub, "f" + i.ToString("D6") + ".txt");
                    string a = Path.Combine(src, nome);
                    string b = Path.Combine(dst, nome);
                    File.WriteAllBytes(a, vuoto);
                    File.SetLastWriteTimeUtc(a, data);
                    File.WriteAllBytes(b, vuoto);
                    File.SetLastWriteTimeUtc(b, data);
                }

                TransferJob job = new TransferJob();
                job.Kind = "Folder";
                job.SourcePath = src;
                job.DestPath = dst;
                job.OpMode = "COPY";
                job.SpeedMode = "NORMAL";
                job.VerifyHash = true;

                Dialogs.TestSummaryAnswer = true;
                Application app = new Application();
                Window win = LoadMainWindow();
                win.ShowInTaskbar = false;
                win.ShowActivated = false;
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.Left = -2400;
                win.Top = -2400;
                MainWindowController ctrl = new MainWindowController(win, new string[0], true);

                win.ContentRendered += (s, e) =>
                {
                    ctrl.SelfTestPrepare(job);
                    ctrl.SelectMainTabForScreenshot("TRANSFERS");
                    Task giro = null;
                    DateTime inizio = DateTime.UtcNow;
                    DateTime ultimoTick = DateTime.UtcNow;
                    double bloccoMaxMs = 0;
                    DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                    t.Tick += (ts, te) =>
                    {
                        try
                        {
                            DateTime ora = DateTime.UtcNow;
                            if (giro != null)
                            {
                                double pausa = (ora - ultimoTick).TotalMilliseconds;
                                if (pausa > bloccoMaxMs) bloccoMaxMs = pausa;
                            }
                            ultimoTick = ora;
                            if ((ora - inizio).TotalSeconds > 240) throw new Exception("tempo scaduto");

                            if (giro == null)
                            {
                                inizio = ora;
                                giro = ctrl.SelfTestStartQueue();
                                return;
                            }
                            if (!giro.IsCompleted) return;
                            if (giro.IsFaulted) throw giro.Exception.GetBaseException();

                            string misure = "file=" + n + " blocco_max_ms=" + (int)bloccoMaxMs + " totale_ms=" + (int)(ora - inizio).TotalMilliseconds;
                            if (job.LastOutcome != "OK") throw new Exception("esito " + job.LastOutcome + " (" + job.SummaryText + ") " + misure);
                            if (job.FilesDone != n) throw new Exception("conteggio file sbagliato: " + job.FilesDone + " invece di " + n + " " + misure);
                            if (bloccoMaxMs > SogliaBloccoMs) throw new Exception("finestra bloccata troppo a lungo " + misure);
                            esito = "SELFTEST_OK " + misure;
                            t.Stop();
                            win.Close();
                        }
                        catch (Exception ex)
                        {
                            esito = "SELFTEST_FAIL: " + ex.Message;
                            t.Stop();
                            win.Close();
                        }
                    };
                    t.Start();
                };

                app.Run(win);
            }
            catch (Exception ex)
            {
                esito = "SELFTEST_FAIL: " + ex.ToString();
            }
            try { File.WriteAllText(logPath, esito, Encoding.UTF8); } catch { }
            return esito.StartsWith("SELFTEST_OK") ? 0 : 2;
        }

        // Finestra vera con un errore imprevisto: prima dentro il motore a lavoro iniziato, poi dentro la finestra.
        // Il programma deve restare aperto, dire cosa è successo, e «Avvia coda» deve poi completare il lavoro.
        private static int RunUiUnexpectedErrorSelfTest(string rootDir)
        {
            string logPath = Path.Combine(rootDir, "selftest_ui_errore_result.txt");
            string esito = "SELFTEST_FAIL: non concluso";
            try
            {
                Directory.CreateDirectory(rootDir);
                // Scritto subito: se il programma cade di colpo resta questa riga come risultato.
                File.WriteAllText(logPath, "SELFTEST_FAIL: il programma si è chiuso da solo", Encoding.UTF8);
                string src = Path.Combine(rootDir, "src");
                string dst = Path.Combine(rootDir, "dst");
                Directory.CreateDirectory(src);
                byte[] payload = new byte[64 * 1024];
                new Random(789).NextBytes(payload);
                for (int i = 0; i < 3; i++) File.WriteAllBytes(Path.Combine(src, "file" + i + ".bin"), payload);

                TransferJob job = new TransferJob();
                job.Kind = "Folder";
                job.SourcePath = src;
                job.DestPath = dst;
                job.OpMode = "COPY";
                job.SpeedMode = "NORMAL";
                job.VerifyHash = true;

                Dialogs.TestSummaryAnswer = true;
                Dialogs.TestAlerts = new List<string>();
                Application app = new Application();
                InstallSafetyNet(app);
                Window win = LoadMainWindow();
                win.ShowInTaskbar = false;
                win.ShowActivated = false;
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.Left = -2400;
                win.Top = -2400;
                MainWindowController ctrl = new MainWindowController(win, new string[0], true);

                win.ContentRendered += (s, e) =>
                {
                    ctrl.SelfTestPrepare(job);
                    Task giro = null;
                    int fase = 0;
                    int avvisiPrima = 0;
                    DateTime inizio = DateTime.UtcNow;
                    DateTime attesaDa = DateTime.UtcNow;
                    DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                    t.Tick += (ts, te) =>
                    {
                        try
                        {
                            if ((DateTime.UtcNow - inizio).TotalSeconds > 60) throw new Exception("tempo scaduto in fase " + fase);
                            if (fase == 0)
                            {
                                // Fase 1: errore imprevisto dentro il motore, a lavoro iniziato.
                                TransferEngine.TestThrowUnexpected = true;
                                giro = ctrl.SelfTestStartQueue();
                                fase = 1;
                            }
                            else if (fase == 1)
                            {
                                if (!giro.IsCompleted) return;
                                TransferEngine.TestThrowUnexpected = false;
                                if (giro.IsFaulted)
                                    throw new Exception("l'errore del motore è arrivato fino alla finestra: nel programma vero si sarebbe chiuso (" + giro.Exception.GetBaseException().Message + ")");
                                if (ctrl.IsRunning) throw new Exception("dopo l'errore la coda risulta ancora in corso");
                                if (job.LastOutcome != "ERRORE") throw new Exception("esito " + job.LastOutcome + " invece di ERRORE");
                                if (string.IsNullOrEmpty(job.SummaryText) || job.SummaryText.IndexOf("guasto finto", StringComparison.OrdinalIgnoreCase) < 0)
                                    throw new Exception("il lavoro non spiega l'errore: " + job.SummaryText);

                                // Fase 2: errore imprevisto dentro la finestra (un aggiornamento dello schermo che va storto).
                                avvisiPrima = Dialogs.TestAlerts.Count;
                                win.Dispatcher.BeginInvoke(new Action(() => { throw new InvalidOperationException("guasto finto nella finestra"); }));
                                attesaDa = DateTime.UtcNow;
                                fase = 2;
                            }
                            else if (fase == 2)
                            {
                                if ((DateTime.UtcNow - attesaDa).TotalMilliseconds < 400) return;
                                if (Dialogs.TestAlerts.Count <= avvisiPrima) throw new Exception("errore nella finestra: nessun avviso mostrato");
                                string cartellaLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                                string[] registri = Directory.Exists(cartellaLog) ? Directory.GetFiles(cartellaLog, "errore_*.txt") : new string[0];
                                if (registri.Length == 0) throw new Exception("errore nella finestra: nessun file errore_*.txt in logs");

                                // Fase 3: dopo tutto questo «Avvia coda» deve completare il lavoro.
                                giro = ctrl.SelfTestStartQueue();
                                fase = 3;
                            }
                            else
                            {
                                if (!giro.IsCompleted) return;
                                if (giro.IsFaulted) throw giro.Exception.GetBaseException();
                                if (job.LastOutcome != "OK") throw new Exception("dopo l'errore la coda non ha completato: esito " + job.LastOutcome + " (" + job.SummaryText + ")");
                                for (int i = 0; i < 3; i++)
                                {
                                    byte[] copia = File.ReadAllBytes(Path.Combine(dst, "file" + i + ".bin"));
                                    if (copia.Length != payload.Length) throw new Exception("copia incompleta: file" + i + ".bin");
                                    for (int k = 0; k < copia.Length; k++)
                                        if (copia[k] != payload[k]) throw new Exception("copia diversa dall'originale: file" + i + ".bin");
                                }
                                esito = "SELFTEST_OK";
                                t.Stop();
                                win.Close();
                            }
                        }
                        catch (Exception ex)
                        {
                            esito = "SELFTEST_FAIL: " + ex.Message;
                            t.Stop();
                            win.Close();
                        }
                    };
                    t.Start();
                };

                app.Run(win);
            }
            catch (Exception ex)
            {
                esito = "SELFTEST_FAIL: " + ex.ToString();
            }
            finally
            {
                TransferEngine.TestThrowUnexpected = false;
            }
            try { File.WriteAllText(logPath, esito, Encoding.UTF8); } catch { }
            return esito == "SELFTEST_OK" ? 0 : 2;
        }

        public static Window LoadMainWindow()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream st = asm.GetManifestResourceStream("MainWindow.xaml"))
            {
                if (st == null) throw new InvalidOperationException("Risorsa MainWindow.xaml non trovata nell'eseguibile.");
                return (Window)XamlReader.Load(st);
            }
        }

        private static void ApplyWindowIcon(Window win)
        {
            try
            {
                using (Bitmap bmp = IconGenerator.DrawBitmap(64))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    ms.Position = 0;
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = ms;
                    bi.EndInit();
                    bi.Freeze();
                    win.Icon = bi;
                }
            }
            catch { }
        }

        private static void SaveWindowPng(Window win, string path)
        {
            FrameworkElement fe = win.Content as FrameworkElement;
            if (fe == null) return;
            fe.UpdateLayout();
            int w = (int)Math.Ceiling(fe.ActualWidth);
            int h = (int)Math.Ceiling(fe.ActualHeight);
            if (w <= 0 || h <= 0) return;

            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(win.Background, null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(fe), null, new Rect(0, 0, w, h));
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                enc.Save(fs);
        }
    }
}
