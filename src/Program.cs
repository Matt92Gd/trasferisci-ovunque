using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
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
                if (args != null)
                {
                    for (int i = 0; i < args.Length - 1; i++)
                    {
                        if (string.Equals(args[i], "--render-demo", StringComparison.OrdinalIgnoreCase))
                            demoDir = args[i + 1];
                        else if (string.Equals(args[i], "--self-test", StringComparison.OrdinalIgnoreCase))
                            selfTestDir = args[i + 1];
                    }
                }

                // Auto-collaudo completo eseguito DENTRO il processo .exe standalone (verifica motore + percorsi >260 char senza PowerShell!)
                if (!string.IsNullOrEmpty(selfTestDir))
                {
                    return RunStandaloneSelfTest(selfTestDir);
                }

                Application app = new Application();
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
