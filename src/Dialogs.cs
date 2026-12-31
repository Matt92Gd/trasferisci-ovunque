using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace TrasferisciOvunque
{
    public static class UiTheme
    {
        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        public static void ApplyDarkTitle(Window w)
        {
            w.SourceInitialized += (s, e) =>
            {
                try { NativeStorage.EnableDarkTitleBar(new WindowInteropHelper(w).Handle); } catch { }
            };
        }

        public static Button MakeButton(string text, string bgHex, string borderHex, string fgHex)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Background = Brush(bgHex);
            btn.BorderBrush = Brush(borderHex);
            btn.Foreground = Brush(fgHex);
            btn.BorderThickness = new Thickness(1);
            btn.Padding = new Thickness(14, 7, 14, 7);
            btn.FontWeight = FontWeights.SemiBold;
            btn.FontSize = 12.5;
            btn.Cursor = Cursors.Hand;

            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = bd;
            btn.Template = tpl;
            return btn;
        }
    }

    public static class Dialogs
    {
        /// <summary>
        /// Finestra di avviso scura moderna (sostituisce i vecchi MessageBox grigi di Windows).
        /// </summary>
        public static void ShowAlert(Window owner, string title, string message, string tone)
        {
            // Solo per le prove automatiche: l'avviso viene annotato invece di aprire una finestra che aspetta un clic.
            if (TestAlerts != null) { TestAlerts.Add(title + ": " + message); return; }
            string accent = tone == "ERROR" ? "#EF4444" : (tone == "WARN" ? "#F59E0B" : "#38BDF8");
            Window w = new Window();
            w.Title = title;
            w.Width = 460;
            w.SizeToContent = SizeToContent.Height;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            if (owner != null) w.Owner = owner;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#F1F5F9");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            Grid g = new Grid { Margin = new Thickness(20) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            Border dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = UiTheme.Brush(accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            head.Children.Add(dot);
            head.Children.Add(new TextBlock { Text = title, FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = UiTheme.Brush("#F8FAFC") });
            g.Children.Add(head);

            TextBlock body = new TextBlock { Text = message, FontSize = 13, Foreground = UiTheme.Brush("#CBD5E1"), TextWrapping = TextWrapping.Wrap, LineHeight = 19, Margin = new Thickness(0, 0, 0, 18) };
            Grid.SetRow(body, 1);
            g.Children.Add(body);

            Button ok = UiTheme.MakeButton("Ho capito", "#0369A1", "#38BDF8", "#FFFFFF");
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            ok.IsDefault = true;
            ok.IsCancel = true;
            ok.Click += (s, e) => w.Close();
            Grid.SetRow(ok, 2);
            g.Children.Add(ok);

            w.Content = g;
            w.ShowDialog();
        }

        /// <summary>
        /// Finestra di conferma scura moderna (usata anche alla chiusura con la X).
        /// Il pulsante sicuro (annulla / resta aperto) è sempre il predefinito.
        /// </summary>
        public static bool ShowConfirm(Window owner, string title, string message, string confirmLabel, string cancelLabel, bool dangerConfirm)
        {
            Window w = new Window();
            w.Title = title;
            w.Width = 470;
            w.SizeToContent = SizeToContent.Height;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            if (owner != null) w.Owner = owner;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#F1F5F9");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            Grid g = new Grid { Margin = new Thickness(20) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            Border dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = UiTheme.Brush(dangerConfirm ? "#F59E0B" : "#38BDF8"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            head.Children.Add(dot);
            head.Children.Add(new TextBlock { Text = title, FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = UiTheme.Brush("#F8FAFC") });
            g.Children.Add(head);

            TextBlock body = new TextBlock { Text = message, FontSize = 13, Foreground = UiTheme.Brush("#CBD5E1"), TextWrapping = TextWrapping.Wrap, LineHeight = 19, Margin = new Thickness(0, 0, 0, 18) };
            Grid.SetRow(body, 1);
            g.Children.Add(body);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(btns, 2);

            Button btnCancel = UiTheme.MakeButton(cancelLabel, "#0369A1", "#38BDF8", "#FFFFFF");
            btnCancel.IsDefault = true;
            btnCancel.IsCancel = true;
            btnCancel.Margin = new Thickness(0, 0, 10, 0);

            Button btnConfirm = dangerConfirm
                ? UiTheme.MakeButton(confirmLabel, "#7F1D1D", "#DC2626", "#FEE2E2")
                : UiTheme.MakeButton(confirmLabel, "#172236", "#334155", "#E2E8F0");
            btnConfirm.Click += (s, e) => { w.DialogResult = true; };

            btns.Children.Add(btnCancel);
            btns.Children.Add(btnConfirm);
            g.Children.Add(btns);

            w.Content = g;
            return w.ShowDialog() == true;
        }

        public static string ShowInput(Window owner, string title, string prompt, string defaultValue)
        {
            Window w = new Window();
            w.Title = title;
            w.Width = 420;
            w.Height = 185;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Owner = owner;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#F1F5F9");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            Grid g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            TextBlock lbl = new TextBlock { Text = prompt, Foreground = UiTheme.Brush("#CBD5E1"), Margin = new Thickness(0, 0, 0, 8), FontSize = 13 };
            TextBox tb = new TextBox
            {
                Text = defaultValue ?? "",
                Background = UiTheme.Brush("#101828"),
                Foreground = UiTheme.Brush("#F8FAFC"),
                BorderBrush = UiTheme.Brush("#38BDF8"),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13
            };
            Grid.SetRow(tb, 1);

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(sp, 2);
            Button ok = UiTheme.MakeButton("Salva", "#15803D", "#22C55E", "#FFFFFF");
            ok.IsDefault = true;
            ok.Margin = new Thickness(0, 0, 8, 0);
            Button cancel = UiTheme.MakeButton("Annulla", "#151F32", "#25344D", "#E2E8F0");
            cancel.IsCancel = true;
            ok.Click += (s, e) => { w.DialogResult = true; };
            sp.Children.Add(ok);
            sp.Children.Add(cancel);

            g.Children.Add(lbl);
            g.Children.Add(tb);
            g.Children.Add(sp);
            w.Content = g;
            w.Loaded += (s, e) => { tb.SelectAll(); tb.Focus(); };

            return w.ShowDialog() == true ? tb.Text.Trim() : null;
        }

        public static string ShowCountdown(Window owner, string mode)
        {
            Window w = new Window();
            w.Title = "Azione automatica al termine";
            w.Width = 450;
            w.Height = 215;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Owner = owner;
            w.Topmost = true;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#F8FAFC");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            string verb = mode == "SHUTDOWN" ? "spento" : "messo in sospensione";
            int secs = 60;
            string outcome = "CANCEL";

            Grid g = new Grid { Margin = new Thickness(20) };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            body.Children.Add(new TextBlock { Text = "Trasferimento completato", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = UiTheme.Brush("#22C55E") });
            TextBlock sub = new TextBlock { Text = "Il PC verrà " + verb + " tra 60 secondi...", FontSize = 13.5, Foreground = UiTheme.Brush("#E2E8F0"), Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            body.Children.Add(sub);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(btns, 1);
            Button now = UiTheme.MakeButton("Esegui subito", "#B45309", "#F59E0B", "#FFFFFF");
            now.Margin = new Thickness(0, 0, 10, 0);
            Button cancel = UiTheme.MakeButton("Annulla", "#151F32", "#38BDF8", "#F8FAFC");
            cancel.IsCancel = true;

            DispatcherTimer dt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            dt.Tick += (s, e) =>
            {
                secs--;
                sub.Text = "Il PC verrà " + verb + " tra " + secs + " secondi...";
                if (secs <= 0) { dt.Stop(); outcome = "EXECUTE"; w.Close(); }
            };
            now.Click += (s, e) => { outcome = "EXECUTE"; w.Close(); };
            cancel.Click += (s, e) => { w.Close(); };
            w.Closing += (s, e) => { dt.Stop(); };

            btns.Children.Add(now);
            btns.Children.Add(cancel);
            g.Children.Add(body);
            g.Children.Add(btns);
            w.Content = g;
            dt.Start();
            w.ShowDialog();
            return outcome;
        }

        public static void ShowGuide(Window owner)
        {
            Window w = new Window();
            w.Title = "Guida rapida — Trasferisci Ovunque v2";
            w.Width = 740;
            w.Height = 640;
            w.MinWidth = 600;
            w.MinHeight = 480;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Owner = owner;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#E2E8F0");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            Grid g = new Grid { Margin = new Thickness(18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            g.Children.Add(new TextBlock { Text = "Guida rapida — Trasferisci Ovunque v2", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = UiTheme.Brush("#38BDF8"), Margin = new Thickness(0, 0, 0, 12) });

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(sv, 1);
            StackPanel stack = new StackPanel();

            Action<string, string, string> addCard = (title, color, text) =>
            {
                Border bd = new Border
                {
                    Background = UiTheme.Brush("#101828"),
                    BorderBrush = UiTheme.Brush("#1C2A40"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(14, 11, 14, 11),
                    Margin = new Thickness(0, 0, 0, 10)
                };
                StackPanel sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = 13.5, Foreground = UiTheme.Brush(color), Margin = new Thickness(0, 0, 0, 5) });
                sp.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = UiTheme.Brush("#CBD5E1"), FontSize = 12.5, LineHeight = 19 });
                bd.Child = sp;
                stack.Children.Add(bd);
            };

            addCard("1. Hash al volo e scrittura sicura", "#38BDF8",
                "• Ogni file viene letto una volta sola mentre il motore calcola l'impronta (XXH64 veloce o SHA-256) e scrive in un file temporaneo (.trasf.part).\n" +
                "• Il file riceve il nome definitivo SOLO dopo la verifica su disco: anche se salta la corrente o si stacca l'USB, nessun file corrotto prende il nome vero.\n" +
                "• Se un file grande si interrompe a metà, alla ripresa il motore controlla i byte già scritti e continua esattamente dal punto in cui era rimasto.");

            addCard("2. Copia, Sposta e Multi-destinazione", "#4ADE80",
                "• COPIA è sempre la scelta predefinita: gli originali non vengono mai toccati.\n" +
                "• SPOSTA verifica sempre l'impronta su disco per ogni singolo file e rimuove gli originali solo se TUTTO riesce al 100% (non passano dal Cestino).\n" +
                "• + 2ª destinazione: puoi copiare la stessa cartella su 2 o più dischi insieme leggendo la sorgente una sola volta.");

            addCard("3. Profili velocità e Disco danneggiato", "#F59E0B",
                "• Delicata: rallenta per non disturbare chi usa lo stesso disco o la rete.\n" +
                "• Normale: 1 flusso alla volta, ideale per video e dischi meccanici.\n" +
                "• Veloce (4x): 4 file in parallelo, ideale per SSD e migliaia di foto/file piccoli.\n" +
                "• Disco danneggiato (solo COPIA): salta i settori illeggibili senza bloccarsi, li annota in danneggiati.txt e crea l'elenco file_da_recuperare_….txt.");

            addCard("4. Verifica archivi (elenco checksum)", "#A855F7",
                "• Puoi attivare 'Salva elenco checksum' durante la copia oppure aprire la sezione 'Verifica file' nel menu a sinistra.\n" +
                "• Anche mesi dopo puoi verificare una cartella contro il file .xxh64 o .sha256 per sapere con certezza se qualche file è cambiato o danneggiato.");

            sv.Content = stack;
            g.Children.Add(sv);

            Button close = UiTheme.MakeButton("Chiudi guida", "#0369A1", "#38BDF8", "#FFFFFF");
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 12, 0, 0);
            close.Click += (s, e) => w.Close();
            Grid.SetRow(close, 2);
            g.Children.Add(close);

            w.Content = g;
            w.ShowDialog();
        }

        public static string ShowFolderBrowser(Window owner, string startPath, string title, DiskInfo[] disks)
        {
            Window w = new Window();
            w.Title = string.IsNullOrEmpty(title) ? "Scegli la cartella" : title;
            w.Width = 700;
            w.Height = 560;
            w.MinWidth = 560;
            w.MinHeight = 440;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Owner = owner;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#E2E8F0");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            Grid root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border topBar = new Border { Background = UiTheme.Brush("#101828"), BorderBrush = UiTheme.Brush("#1C2A40"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8) };
            Grid tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel tsp = new StackPanel();
            tsp.Children.Add(new TextBlock { Text = "Percorso (puoi scrivere anche \\\\server\\cartella e premere INVIO):", FontSize = 11, Foreground = UiTheme.Brush("#64748B") });
            TextBox txtPath = new TextBox { Background = UiTheme.Brush("#0A111F"), Foreground = UiTheme.Brush("#38BDF8"), BorderBrush = UiTheme.Brush("#243247"), FontWeight = FontWeights.Bold, FontSize = 13, Padding = new Thickness(7, 5, 7, 5), Margin = new Thickness(0, 4, 0, 0) };
            tsp.Children.Add(txtPath);
            TextBlock txtFree = new TextBlock { Text = "Liberi: —", Foreground = UiTheme.Brush("#4ADE80"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            Grid.SetColumn(txtFree, 1);
            tg.Children.Add(tsp);
            tg.Children.Add(txtFree);
            topBar.Child = tg;
            root.Children.Add(topBar);

            WrapPanel drivesPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            Grid.SetRow(drivesPanel, 1);
            root.Children.Add(drivesPanel);

            StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetRow(tools, 2);
            Button btnUp = UiTheme.MakeButton("Cartella superiore", "#151F32", "#25344D", "#E2E8F0");
            btnUp.Margin = new Thickness(0, 0, 8, 0);
            Button btnNew = UiTheme.MakeButton("+ Nuova cartella", "#0369A1", "#38BDF8", "#FFFFFF");
            btnNew.Margin = new Thickness(0, 0, 8, 0);
            Button btnRef = UiTheme.MakeButton("Aggiorna", "#151F32", "#25344D", "#E2E8F0");
            tools.Children.Add(btnUp);
            tools.Children.Add(btnNew);
            tools.Children.Add(btnRef);
            root.Children.Add(tools);

            Border listCard = new Border { Background = UiTheme.Brush("#101828"), BorderBrush = UiTheme.Brush("#1C2A40"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(4) };
            Grid.SetRow(listCard, 3);
            ListBox lst = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = UiTheme.Brush("#F1F5F9"), FontSize = 13 };
            listCard.Child = lst;
            root.Children.Add(listCard);

            Border newPanel = new Border { Visibility = Visibility.Collapsed, Background = UiTheme.Brush("#101828"), BorderBrush = UiTheme.Brush("#38BDF8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(0, 8, 0, 0) };
            Grid.SetRow(newPanel, 4);
            Grid ng = new Grid();
            ng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ng.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ng.Children.Add(new TextBlock { Text = "Nome cartella:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            TextBox txtNewName = new TextBox { Background = UiTheme.Brush("#0A111F"), Foreground = UiTheme.Brush("#F8FAFC"), BorderBrush = UiTheme.Brush("#334155"), Padding = new Thickness(6, 4, 6, 4) };
            Grid.SetColumn(txtNewName, 1);
            Button btnCreate = UiTheme.MakeButton("Crea", "#15803D", "#22C55E", "#FFFFFF");
            btnCreate.Margin = new Thickness(8, 0, 6, 0);
            Grid.SetColumn(btnCreate, 2);
            Button btnCreateNo = UiTheme.MakeButton("Annulla", "#151F32", "#25344D", "#E2E8F0");
            Grid.SetColumn(btnCreateNo, 3);
            ng.Children.Add(txtNewName);
            ng.Children.Add(btnCreate);
            ng.Children.Add(btnCreateNo);
            newPanel.Child = ng;
            root.Children.Add(newPanel);

            Grid footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            Grid.SetRow(footer, 5);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.Children.Add(new TextBlock { Text = "Doppio clic su una cartella per aprirla.", VerticalAlignment = VerticalAlignment.Center, Foreground = UiTheme.Brush("#64748B"), FontSize = 12 });
            Button btnUse = UiTheme.MakeButton("Usa questa cartella", "#15803D", "#22C55E", "#FFFFFF");
            btnUse.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(btnUse, 1);
            Button btnCancel = UiTheme.MakeButton("Annulla", "#151F32", "#25344D", "#E2E8F0");
            btnCancel.IsCancel = true;
            Grid.SetColumn(btnCancel, 2);
            footer.Children.Add(btnUse);
            footer.Children.Add(btnCancel);
            root.Children.Add(footer);

            w.Content = root;

            string current = "";
            string chosen = null;

            Action<string> open = (where) =>
            {
                string p = NativeStorage.CleanPath(where);
                w.Cursor = Cursors.Wait;
                try
                {
                    if (string.IsNullOrEmpty(p)) throw new Exception("Scrivi un percorso completo, es. D:\\Foto oppure \\\\server\\cartella");
                    string[] dirs = Directory.GetDirectories(NativeStorage.LongPath(p));
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    current = p;
                    lst.Items.Clear();
                    for (int i = 0; i < dirs.Length; i++) lst.Items.Add(Path.GetFileName(dirs[i]));
                    long[] sp = NativeStorage.GetSpaceInfo(p);
                    txtFree.Text = sp != null ? "Liberi: " + NativeStorage.FormatSize(sp[0]) : "Liberi: N/D";
                }
                catch (Exception ex)
                {
                    ShowAlert(w, "Cartella non aperta", "Non riesco ad aprire questa cartella:\n" + ex.Message, "WARN");
                }
                finally { w.Cursor = null; }
                txtPath.Text = current;
                btnUp.IsEnabled = !string.IsNullOrEmpty(current) && !NativeStorage.IsRoot(current);
                btnUse.IsEnabled = !string.IsNullOrEmpty(current);
                btnNew.IsEnabled = !string.IsNullOrEmpty(current);
            };

            if (disks != null)
            {
                for (int i = 0; i < disks.Length; i++)
                {
                    DiskInfo d = disks[i];
                    string label = d.Etichetta.Length > 14 ? d.Etichetta.Substring(0, 13) + "…" : d.Etichetta;
                    Button b = UiTheme.MakeButton(d.Nome.Substring(0, 2) + " " + label, "#13253E", "#0284C7", "#E0F2FE");
                    b.Padding = new Thickness(9, 4, 9, 4);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    b.FontSize = 11.5;
                    string tag = d.Nome;
                    b.Click += (s, e) => open(tag);
                    drivesPanel.Children.Add(b);
                }
            }

            txtPath.KeyDown += (s, e) => { if (e.Key == Key.Return) { e.Handled = true; open(txtPath.Text); } };
            btnUp.Click += (s, e) => { string par = Path.GetDirectoryName(current); if (!string.IsNullOrEmpty(par)) open(par); };
            btnRef.Click += (s, e) => { if (!string.IsNullOrEmpty(current)) open(current); };
            lst.MouseDoubleClick += (s, e) => { if (lst.SelectedItem != null) open(NativeStorage.CombinePath(current, lst.SelectedItem.ToString())); };
            btnNew.Click += (s, e) => { newPanel.Visibility = Visibility.Visible; txtNewName.Text = ""; txtNewName.Focus(); };
            btnCreateNo.Click += (s, e) => { newPanel.Visibility = Visibility.Collapsed; };
            btnCreate.Click += (s, e) =>
            {
                string name = txtNewName.Text.Trim();
                if (string.IsNullOrEmpty(name)) return;
                if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { ShowAlert(w, "Nome non valido", "Il nome contiene caratteri che Windows non accetta.", "WARN"); return; }
                try
                {
                    string np = NativeStorage.CombinePath(current, name);
                    Directory.CreateDirectory(NativeStorage.LongPath(np));
                    newPanel.Visibility = Visibility.Collapsed;
                    open(np);
                }
                catch (Exception ex) { ShowAlert(w, "Errore", "Non riesco a creare la cartella:\n" + ex.Message, "ERROR"); }
            };
            btnUse.Click += (s, e) =>
            {
                if (!string.Equals(txtPath.Text.Trim().TrimEnd('\\'), current.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    open(txtPath.Text);
                    return;
                }
                chosen = current;
                w.DialogResult = true;
            };

            string init = NativeStorage.CleanPath(startPath);
            if (!string.IsNullOrEmpty(init)) init = NativeStorage.ExistingParent(init);
            if (string.IsNullOrEmpty(init)) init = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            w.ContentRendered += (s, e) => open(init);

            return w.ShowDialog() == true ? chosen : null;
        }

        // Hook usato SOLO dall'auto-collaudo della finestra (--self-test-ui): risponde al riepilogo senza mostrarlo.
        public static bool? TestSummaryAnswer = null;
        public static List<string> TestAlerts = null;

        public static bool ShowSummary(Window owner, List<TransferJob> jobs, Dictionary<string, TransferPlan> plans, string damagedRegistryPath, bool dryRunOnly)
        {
            if (TestSummaryAnswer.HasValue) return TestSummaryAnswer.Value;

            Window w = new Window();
            w.Title = dryRunOnly ? "Simulazione (nessun file modificato)" : "Riepilogo prima di partire";
            w.Width = 860;
            w.MinWidth = 660;
            w.MaxHeight = 820;
            w.SizeToContent = SizeToContent.Height;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.Owner = owner;
            w.Background = UiTheme.Brush("#080D18");
            w.Foreground = UiTheme.Brush("#E2E8F0");
            w.FontFamily = new FontFamily("Segoe UI");
            UiTheme.ApplyDarkTitle(w);

            Grid root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock txtTitle = new TextBlock { FontSize = 18.5, FontWeight = FontWeights.Bold, Foreground = UiTheme.Brush("#F8FAFC"), Margin = new Thickness(0, 0, 0, 12) };
            root.Children.Add(txtTitle);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(sv, 1);
            StackPanel content = new StackPanel();
            sv.Content = content;
            root.Children.Add(sv);

            StackPanel jobsPanel = new StackPanel();
            content.Children.Add(jobsPanel);

            content.Children.Add(new TextBlock { Text = "SPAZIO SU DISCO", FontWeight = FontWeights.Bold, FontSize = 11, Foreground = UiTheme.Brush("#64748B"), Margin = new Thickness(0, 6, 0, 6) });
            StackPanel spacePanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            content.Children.Add(spacePanel);

            Border diffBox = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = UiTheme.Brush("#2B1706"),
                BorderBrush = UiTheme.Brush("#D97706"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel diffSp = new StackPanel();
            TextBlock txtDiffHead = new TextBlock { Foreground = UiTheme.Brush("#FDE68A"), FontWeight = FontWeights.SemiBold, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            RadioButton rbLeave = new RadioButton { GroupName = "ConfChoice", IsChecked = true, Foreground = UiTheme.Brush("#F8FAFC"), Margin = new Thickness(0, 0, 0, 5), Content = "Lascia quelli già presenti (consigliato): questi file non vengono toccati" };
            RadioButton rbReplace = new RadioButton { GroupName = "ConfChoice", Foreground = UiTheme.Brush("#FCA5A5"), Margin = new Thickness(0, 0, 0, 8), Content = "Sostituiscili con quelli dell'origine: quelli in destinazione andranno persi" };
            TextBox txtDiffList = new TextBox
            {
                IsReadOnly = true, MaxHeight = 110, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Background = UiTheme.Brush("#080D18"),
                Foreground = UiTheme.Brush("#CBD5E1"), BorderBrush = UiTheme.Brush("#78350F"), FontSize = 11, Padding = new Thickness(6, 4, 6, 4)
            };
            diffSp.Children.Add(txtDiffHead);
            diffSp.Children.Add(rbLeave);
            diffSp.Children.Add(rbReplace);
            diffSp.Children.Add(txtDiffList);
            diffBox.Child = diffSp;
            content.Children.Add(diffBox);

            CheckBox chkRetry = new CheckBox { Visibility = Visibility.Collapsed, Foreground = UiTheme.Brush("#FDE68A"), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 10) };
            content.Children.Add(chkRetry);

            Border warnBox = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = UiTheme.Brush("#101828"),
                BorderBrush = UiTheme.Brush("#243247"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12)
            };
            TextBlock txtWarn = new TextBlock { Foreground = UiTheme.Brush("#CBD5E1"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, LineHeight = 18 };
            warnBox.Child = txtWarn;
            content.Children.Add(warnBox);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Grid.SetRow(btns, 2);
            Button btnNo = UiTheme.MakeButton(dryRunOnly ? "Chiudi" : "Annulla", "#151F32", "#25344D", "#E2E8F0");
            btnNo.IsCancel = true;
            btnNo.Margin = new Thickness(0, 0, 10, 0);
            Button btnGo = UiTheme.MakeButton("▶ Parti", "#15803D", "#22C55E", "#FFFFFF");
            btnGo.Padding = new Thickness(20, 8, 20, 8);
            btns.Children.Add(btnNo);
            if (!dryRunOnly) btns.Children.Add(btnGo);
            root.Children.Add(btns);
            w.Content = root;

            List<string> warnings = new List<string>();
            List<string> blockers = new List<string>();
            List<string> diffLines = new List<string>();
            long totFiles = 0, totBytes = 0;
            int totDiff = 0, markedBroken = 0;
            bool hasMove = false;
            int allReplaceCount = 0;

            for (int i = 0; i < jobs.Count; i++)
            {
                TransferJob j = jobs[i];
                TransferPlan p = plans[j.Id];
                int nu = p.Conta(FileState.Nuovo);
                int ug = p.Conta(FileState.Uguale);
                int di = p.Conta(FileState.Diverso);
                int resumeCount = 0;
                for (int k = 0; k < p.Voci.Count; k++) if (p.Voci[k].Parziale) resumeCount++;

                totFiles += p.Voci.Count;
                totBytes += p.PesoTotale;
                totDiff += di;
                if (j.OpMode == "MOVE") hasMove = true;
                if (j.Conflitti == "SOSTITUISCI") allReplaceCount++;

                if (j.SpeedMode == "DAMAGED")
                {
                    markedBroken += FragileEngine.CountAlreadyMarked(p, damagedRegistryPath);
                    warnings.Add("Disco danneggiato: i file illeggibili vengono saltati e salvati in file_da_recuperare_….txt.");
                }

                Border card = new Border
                {
                    Background = UiTheme.Brush("#101828"),
                    BorderBrush = UiTheme.Brush("#1C2A40"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                StackPanel csp = new StackPanel();
                string headColor = j.OpMode == "MOVE" ? "#C084FC" : "#4ADE80";
                csp.Children.Add(new TextBlock { Text = j.AzioneLabel + "   " + j.OrigineLabel, Foreground = UiTheme.Brush(headColor), FontWeight = FontWeights.SemiBold, FontSize = 13, TextWrapping = TextWrapping.Wrap });
                List<string> dests = j.AllDestinations();
                for (int d = 0; d < dests.Count; d++)
                    csp.Children.Add(new TextBlock { Text = (d == 0 ? "in   " : "+   ") + dests[d], Foreground = UiTheme.Brush("#38BDF8"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap });

                string info = p.Voci.Count + " file, " + NativeStorage.FormatSize(p.PesoTotale)
                    + "   ·   da copiare: " + nu + " (" + NativeStorage.FormatSize(p.Peso(FileState.Nuovo)) + ")"
                    + (ug > 0 ? "   ·   già presenti uguali: " + ug : "")
                    + (di > 0 ? "   ·   diversi: " + di : "")
                    + (resumeCount > 0 ? "   ·   ripresa a metà file: " + resumeCount : "")
                    + "   ·   " + HashFactory.Label(j.HashMode) + (j.VerifyHash || j.OpMode == "MOVE" ? " verificato" : "");
                csp.Children.Add(new TextBlock { Text = info, Foreground = UiTheme.Brush("#CBD5E1"), FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });

                if (j.Escludi.Count > 0)
                {
                    csp.Children.Add(new TextBlock
                    {
                        Text = "esclusi (" + string.Join("; ", j.Escludi.ToArray()) + "): " + p.FileEsclusi + " file e " + p.CartelleEscluse + " cartelle" + (j.OpMode == "MOVE" ? " (restano in origine)" : ""),
                        Foreground = UiTheme.Brush("#FBBF24"), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                card.Child = csp;
                jobsPanel.Children.Add(card);

                for (int e = 0; e < p.Errori.Count && e < 5; e++) warnings.Add(p.Errori[e]);
                if (p.Errori.Count > 0)
                {
                    if (p.Voci.Count == 0) blockers.Add("Non riesco a leggere: " + j.OrigineLabel);
                    else if (j.OpMode == "MOVE") warnings.Add("Alcune parti non si leggono: il resto verrà copiato, ma nessun originale verrà tolto.");
                }
                if (p.Collegamenti > 0) warnings.Add(p.Collegamenti + " collegamenti simbolici non verranno seguiti.");
                for (int d = 0; d < dests.Count; d++)
                {
                    if (p.FilePiuGrande >= 4294967296L && string.Equals(NativeStorage.FormatOf(dests[d]), "FAT32", StringComparison.OrdinalIgnoreCase))
                        warnings.Add(dests[d] + " è in formato FAT32: non accetta file da 4 GB in su.");
                }

                for (int k = 0; k < p.Voci.Count && diffLines.Count < 200; k++)
                {
                    PlanEntry v = p.Voci[k];
                    if (v.Stato == FileState.Diverso)
                    {
                        diffLines.Add(v.Rel + "    origine: " + NativeStorage.FormatSize(v.Len) + ", " + v.Mt.ToLocalTime().ToString("dd/MM/yyyy HH:mm")
                            + "    di là: " + NativeStorage.FormatSize(v.DLen) + ", " + v.DMt.ToLocalTime().ToString("dd/MM/yyyy HH:mm")
                            + (string.IsNullOrEmpty(v.Nota) ? "" : " (" + v.Nota + ")"));
                    }
                }
            }

            List<TransferPlan> allPlans = new List<TransferPlan>();
            for (int i = 0; i < jobs.Count; i++) allPlans.Add(plans[jobs[i].Id]);
            string[] collisions = NativeStorage.FindQueueCollisions(allPlans);
            if (collisions.Length > 0)
                blockers.Add("Due lavori scriverebbero sullo stesso file (" + collisions.Length + " casi, es. " + collisions[0] + "). Modifica la coda.");

            txtTitle.Text = (dryRunOnly ? "Simulazione" : "Riepilogo") + ": " + totFiles + " file, " + NativeStorage.FormatSize(totBytes);

            if (totDiff > 0)
            {
                diffBox.Visibility = Visibility.Visible;
                txtDiffHead.Text = totDiff == 1
                    ? "1 file esiste già nella destinazione, ma è diverso. Cosa faccio?"
                    : totDiff + " file esistono già nella destinazione, ma sono diversi. Cosa faccio?";
                txtDiffList.Text = string.Join("\r\n", diffLines.ToArray()) + (totDiff > diffLines.Count ? "\r\n... e altri " + (totDiff - diffLines.Count) : "");
                if (allReplaceCount == jobs.Count && jobs.Count > 0) rbReplace.IsChecked = true;
            }

            Action refreshSpace = () =>
            {
                bool sost = rbReplace.IsChecked == true;
                bool missingSpace = false;
                spacePanel.Children.Clear();

                Dictionary<string, long> needByVol = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> sampleByVol = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, long[]> spaceByVol = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < jobs.Count; i++)
                {
                    TransferJob j = jobs[i];
                    TransferPlan p = plans[j.Id];
                    List<string> dests = j.AllDestinations();
                    for (int d = 0; d < dests.Count; d++)
                    {
                        string vol = NativeStorage.VolumeOf(dests[d]);
                        if (string.IsNullOrEmpty(vol)) vol = dests[d];
                        if (!sampleByVol.ContainsKey(vol))
                        {
                            sampleByVol[vol] = dests[d];
                            spaceByVol[vol] = NativeStorage.GetSpaceInfo(dests[d]);
                            needByVol[vol] = 0;
                        }
                        long[] sInfo = spaceByVol[vol];
                        long cluster = sInfo != null ? sInfo[2] : 4096;
                        needByVol[vol] += p.SpazioServe(cluster, sost);
                    }
                }

                foreach (KeyValuePair<string, long> kv in needByVol)
                {
                    long[] sInfo = spaceByVol[kv.Key];
                    if (sInfo == null)
                    {
                        missingSpace = true;
                        spacePanel.Children.Add(new TextBlock { Text = "✕  " + sampleByVol[kv.Key] + ": destinazione non raggiungibile", Foreground = UiTheme.Brush("#FCA5A5"), FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
                        continue;
                    }
                    long need = kv.Value;
                    string line = kv.Key + "   servono " + NativeStorage.FormatSize(need) + "   ·   liberi ora " + NativeStorage.FormatSize(sInfo[0]);
                    if (need > sInfo[0])
                    {
                        missingSpace = true;
                        spacePanel.Children.Add(new TextBlock { Text = "✕  " + line + "   ·   MANCANO " + NativeStorage.FormatSize(need - sInfo[0]), Foreground = UiTheme.Brush("#FCA5A5"), FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
                    }
                    else
                    {
                        long after = sInfo[0] - need;
                        string col = after < 1073741824L ? "#FBBF24" : "#4ADE80";
                        spacePanel.Children.Add(new TextBlock { Text = "✔  " + line + "   ·   resteranno " + NativeStorage.FormatSize(after), Foreground = UiTheme.Brush(col), FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
                    }
                }
                btnGo.IsEnabled = !missingSpace && blockers.Count == 0;
            };

            rbLeave.Checked += (s, e) => refreshSpace();
            rbReplace.Checked += (s, e) => refreshSpace();
            refreshSpace();

            if (hasMove)
            {
                warnings.Insert(0, "SPOSTA: ogni file viene verificato via hash su disco e gli originali vengono tolti solo se tutto riesce al 100% (non passano dal Cestino).");
                btnGo.Content = "▶ Parti (copia, verifica e togli originali)";
                btnGo.Background = UiTheme.Brush("#7E22CE");
                btnGo.BorderBrush = UiTheme.Brush("#C084FC");
            }

            if (markedBroken > 0)
            {
                chkRetry.Visibility = Visibility.Visible;
                chkRetry.Content = markedBroken == 1
                    ? "Riprova anche 1 file già segnato come illeggibile (altrimenti lo salto)"
                    : "Riprova anche " + markedBroken + " file già segnati come illeggibili (altrimenti li salto)";
            }

            List<string> uniqueNotes = new List<string>();
            for (int i = 0; i < blockers.Count; i++) uniqueNotes.Add("✕  " + blockers[i]);
            HashSet<string> seenW = new HashSet<string>();
            for (int i = 0; i < warnings.Count; i++) if (seenW.Add(warnings[i])) uniqueNotes.Add("•  " + warnings[i]);
            if (uniqueNotes.Count > 0)
            {
                warnBox.Visibility = Visibility.Visible;
                txtWarn.Text = string.Join("\n", uniqueNotes.ToArray());
            }

            btnGo.Click += (s, e) => { w.DialogResult = true; };
            if (w.ShowDialog() != true) return false;

            string conf = rbReplace.IsChecked == true ? "SOSTITUISCI" : "LASCIA";
            bool retry = chkRetry.IsChecked == true;
            for (int i = 0; i < jobs.Count; i++)
            {
                jobs[i].Conflitti = conf;
                jobs[i].Riprova = retry;
            }
            return true;
        }
    }
}
