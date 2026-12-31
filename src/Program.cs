using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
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
                if (args != null)
                {
                    for (int i = 0; i < args.Length - 1; i++)
                    {
                        if (string.Equals(args[i], "--render-demo", StringComparison.OrdinalIgnoreCase))
                            demoDir = args[i + 1];
                    }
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
                    win.Left = -2000;
                    win.Top = -2000;
                    win.ContentRendered += (s, e) =>
                    {
                        try
                        {
                            ctrl.PopulateDemoForScreenshots();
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
                                if (step == 0)
                                {
                                    Directory.CreateDirectory(demoDir);
                                    SaveWindowPng(win, Path.Combine(demoDir, "screenshot-finestra.png"));
                                    ctrl.SelectMainTabForScreenshot("NEW");
                                    step = 1;
                                }
                                else
                                {
                                    t.Stop();
                                    SaveWindowPng(win, Path.Combine(demoDir, "screenshot-nuovo.png"));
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
                MessageBox.Show("Errore avvio Trasferisci Ovunque:\n" + ex.Message, "Errore", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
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
