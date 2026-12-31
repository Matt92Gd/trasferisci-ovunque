using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TrasferisciOvunque
{
    public sealed class MainWindowController
    {
        private readonly Window _win;
        private readonly string _appDir;
        private readonly string _configPath;
        private readonly string _queuePath;
        private readonly string _damagedPath;
        private readonly string _logsDir;

        private AppConfig _cfg;
        private DiskInfo[] _disks = new DiskInfo[0];
        private readonly ObservableCollection<TransferJob> _queue = new ObservableCollection<TransferJob>();
        private readonly List<string> _extraDests = new List<string>();
        private readonly List<string> _pickedSourceFiles = new List<string>();
        private bool _sourceIsMultiFiles;

        private readonly bool _isDemoMode;
        private readonly TransferEngine _engine = new TransferEngine();
        private volatile bool _isRunning;
        private volatile bool _verifyCancel;
        private bool _isVerifying;
        private TransferJob _activeJob;
        private string _activeFilter = "ALL";
        private double _peakSpeedMBs;

        // Controlli UI principali
        private RadioButton _tabTransfers, _tabNewJob, _tabVerify;
        private Grid _viewTransfers, _viewVerify;
        private ScrollViewer _viewNewJob;
        private TextBlock _txtDiskBadge, _txtSelFrom, _txtSelTo, _txtSelSpaceAfter, _txtSelTechBadge;
        private TextBlock _txtLiveHeadline, _txtLivePeak, _txtGraphWatermark, _txtDetailMeta, _txtJobDetails;
        private TextBlock _txtSourceSummary, _txtDestSpace, _txtSendToStatus, _txtVerifyStatus, _txtFooterStatus;
        private Button _btnRefreshDisksTop, _btnGuide, _btnQuickNew, _btnStartQueue, _btnPauseResume, _btnCancelRun;
        private Button _btnSimulate, _btnRemoveSelected, _btnClearDone, _btnPickSrcFolder, _btnPickSrcFiles;
        private Button _btnPickDest, _btnAddExtraDest, _btnSaveFavorite, _btnServer, _btnToggleSendTo;
        private Button _btnAddToQueue, _btnRunNow, _btnPickManifest, _btnPickVerifyFolder, _btnRunVerify, _btnGenXxh, _btnGenSha, _btnCancelVerify, _btnOpenLogs;
        private RadioButton _fltAll, _fltActive, _fltAttention, _fltDone;
        private RadioButton _subTabFiles, _subTabDetails, _subTabIssues, _subTabLog;
        private RadioButton _rbCopy, _rbMove, _rbGentle, _rbNormal, _rbFast, _rbDamaged, _rbXxh64, _rbSha256;
        private CheckBox _chkCreateSubfolder, _chkVerifyHash, _chkSaveChecksums, _chkNtfy, _chkKeepAwake, _chkSound;
        private ComboBox _cmbAfter;
        private TextBox _txtSource, _txtDest, _txtEscludi, _txtServer, _txtNtfyTopic, _txtJobLog, _txtVerifyManifest, _txtVerifyFolder;
        private ListView _lvQueue, _lvFiles, _lvIssues, _lvVerify;
        private ScrollViewer _panelDetails;
        private StackPanel _emptyQueueHint;
        private WrapPanel _panelDisks, _panelExtraDests, _panelFavorites;
        private Grid _rowExtraDests;
        private Canvas _speedCanvas;
        private ProgressBar _pbVerify;

        public MainWindowController(Window win, string[] startupArgs, bool isDemoMode)
        {
            _isDemoMode = isDemoMode;
            _win = win;
            _appDir = AppDomain.CurrentDomain.BaseDirectory;
            NativeStorage.ProgramDir = _appDir;
            _configPath = Path.Combine(_appDir, "config.json");
            _queuePath = Path.Combine(_appDir, "queue.json");
            _damagedPath = Path.Combine(_appDir, "danneggiati.txt");
            _logsDir = Path.Combine(_appDir, "logs");

            UiTheme.ApplyDarkTitle(_win);
            BindControls();
            WireEvents();
            if (!isDemoMode)
            {
                LoadState();
                ApplyStartupArgs(startupArgs);
                RefreshDisksAsync();
            }
            else
            {
                _cfg = AppConfig.CreateDefault();
            }
            UpdateFilterCounts();
            RefreshSendToStatus();
        }

        public MainWindowController(Window win, string[] startupArgs) : this(win, startupArgs, false) { }

        private T Find<T>(string name) where T : class
        {
            return (T)_win.FindName(name);
        }

        private void BindControls()
        {
            _tabTransfers = Find<RadioButton>("TabTransfers");
            _tabNewJob = Find<RadioButton>("TabNewJob");
            _tabVerify = Find<RadioButton>("TabVerify");
            _viewTransfers = Find<Grid>("ViewTransfers");
            _viewNewJob = Find<ScrollViewer>("ViewNewJob");
            _viewVerify = Find<Grid>("ViewVerify");

            _txtDiskBadge = Find<TextBlock>("TxtDiskBadge");
            _txtSelFrom = Find<TextBlock>("TxtSelFrom");
            _txtSelTo = Find<TextBlock>("TxtSelTo");
            _txtSelSpaceAfter = Find<TextBlock>("TxtSelSpaceAfter");
            _txtSelTechBadge = Find<TextBlock>("TxtSelTechBadge");
            _txtLiveHeadline = Find<TextBlock>("TxtLiveHeadline");
            _txtLivePeak = Find<TextBlock>("TxtLivePeak");
            _txtGraphWatermark = Find<TextBlock>("TxtGraphWatermark");
            _txtDetailMeta = Find<TextBlock>("TxtDetailMeta");
            _txtJobDetails = Find<TextBlock>("TxtJobDetails");
            _txtSourceSummary = Find<TextBlock>("TxtSourceSummary");
            _txtDestSpace = Find<TextBlock>("TxtDestSpace");
            _txtSendToStatus = Find<TextBlock>("TxtSendToStatus");
            _txtVerifyStatus = Find<TextBlock>("TxtVerifyStatus");
            _txtFooterStatus = Find<TextBlock>("TxtFooterStatus");

            _btnRefreshDisksTop = Find<Button>("BtnRefreshDisksTop");
            _btnGuide = Find<Button>("BtnGuide");
            _btnQuickNew = Find<Button>("BtnQuickNew");
            _btnStartQueue = Find<Button>("BtnStartQueue");
            _btnPauseResume = Find<Button>("BtnPauseResume");
            _btnCancelRun = Find<Button>("BtnCancelRun");
            _btnSimulate = Find<Button>("BtnSimulate");
            _btnRemoveSelected = Find<Button>("BtnRemoveSelected");
            _btnClearDone = Find<Button>("BtnClearDone");
            _btnPickSrcFolder = Find<Button>("BtnPickSrcFolder");
            _btnPickSrcFiles = Find<Button>("BtnPickSrcFiles");
            _btnPickDest = Find<Button>("BtnPickDest");
            _btnAddExtraDest = Find<Button>("BtnAddExtraDest");
            _btnSaveFavorite = Find<Button>("BtnSaveFavorite");
            _btnServer = Find<Button>("BtnServer");
            _btnToggleSendTo = Find<Button>("BtnToggleSendTo");
            _btnAddToQueue = Find<Button>("BtnAddToQueue");
            _btnRunNow = Find<Button>("BtnRunNow");
            _btnPickManifest = Find<Button>("BtnPickManifest");
            _btnPickVerifyFolder = Find<Button>("BtnPickVerifyFolder");
            _btnRunVerify = Find<Button>("BtnRunVerify");
            _btnGenXxh = Find<Button>("BtnGenXxh");
            _btnGenSha = Find<Button>("BtnGenSha");
            _btnCancelVerify = Find<Button>("BtnCancelVerify");
            _btnOpenLogs = Find<Button>("BtnOpenLogs");

            _fltAll = Find<RadioButton>("FltAll");
            _fltActive = Find<RadioButton>("FltActive");
            _fltAttention = Find<RadioButton>("FltAttention");
            _fltDone = Find<RadioButton>("FltDone");

            _subTabFiles = Find<RadioButton>("SubTabFiles");
            _subTabDetails = Find<RadioButton>("SubTabDetails");
            _subTabIssues = Find<RadioButton>("SubTabIssues");
            _subTabLog = Find<RadioButton>("SubTabLog");

            _rbCopy = Find<RadioButton>("RbCopy");
            _rbMove = Find<RadioButton>("RbMove");
            _rbGentle = Find<RadioButton>("RbGentle");
            _rbNormal = Find<RadioButton>("RbNormal");
            _rbFast = Find<RadioButton>("RbFast");
            _rbDamaged = Find<RadioButton>("RbDamaged");
            _rbXxh64 = Find<RadioButton>("RbXxh64");
            _rbSha256 = Find<RadioButton>("RbSha256");

            _chkCreateSubfolder = Find<CheckBox>("ChkCreateSubfolder");
            _chkVerifyHash = Find<CheckBox>("ChkVerifyHash");
            _chkSaveChecksums = Find<CheckBox>("ChkSaveChecksums");
            _chkNtfy = Find<CheckBox>("ChkNtfy");
            _chkKeepAwake = Find<CheckBox>("ChkKeepAwake");
            _chkSound = Find<CheckBox>("ChkSound");
            _cmbAfter = Find<ComboBox>("CmbAfter");

            _txtSource = Find<TextBox>("TxtSource");
            _txtDest = Find<TextBox>("TxtDest");
            _txtEscludi = Find<TextBox>("TxtEscludi");
            _txtServer = Find<TextBox>("TxtServer");
            _txtNtfyTopic = Find<TextBox>("TxtNtfyTopic");
            _txtJobLog = Find<TextBox>("TxtJobLog");
            _txtVerifyManifest = Find<TextBox>("TxtVerifyManifest");
            _txtVerifyFolder = Find<TextBox>("TxtVerifyFolder");

            _lvQueue = Find<ListView>("LvQueue");
            _lvFiles = Find<ListView>("LvFiles");
            _lvIssues = Find<ListView>("LvIssues");
            _lvVerify = Find<ListView>("LvVerify");
            _panelDetails = Find<ScrollViewer>("PanelDetails");
            _emptyQueueHint = Find<StackPanel>("EmptyQueueHint");
            _panelDisks = Find<WrapPanel>("PanelDisks");
            _panelExtraDests = Find<WrapPanel>("PanelExtraDests");
            _panelFavorites = Find<WrapPanel>("PanelFavorites");
            _rowExtraDests = Find<Grid>("RowExtraDests");
            _speedCanvas = Find<Canvas>("SpeedCanvas");
            _pbVerify = Find<ProgressBar>("PbVerify");

            _lvQueue.ItemsSource = _queue;
        }

        private void WireEvents()
        {
            // Navigazione principale
            _tabTransfers.Checked += (s, e) => SwitchMainView("TRANSFERS");
            _tabNewJob.Checked += (s, e) => SwitchMainView("NEW");
            _tabVerify.Checked += (s, e) => SwitchMainView("VERIFY");

            _btnQuickNew.Click += (s, e) => { _tabNewJob.IsChecked = true; };
            _btnRefreshDisksTop.Click += (s, e) => RefreshDisksAsync();
            _btnGuide.Click += (s, e) => Dialogs.ShowGuide(_win);
            _btnOpenLogs.Click += (s, e) => OpenLogsFolder();

            // Drag & Drop ovunque nella finestra
            _win.PreviewDragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            _win.Drop += (s, e) =>
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (dropped != null && dropped.Length > 0)
                {
                    HandleDroppedPaths(dropped);
                    _tabNewJob.IsChecked = true;
                }
            };

            // Filtri coda
            _fltAll.Checked += (s, e) => SetQueueFilter("ALL");
            _fltActive.Checked += (s, e) => SetQueueFilter("ACTIVE");
            _fltAttention.Checked += (s, e) => SetQueueFilter("ATTENTION");
            _fltDone.Checked += (s, e) => SetQueueFilter("DONE");

            // Sub-tab Master-Detail
            _subTabFiles.Checked += (s, e) => SwitchDetailView("FILES");
            _subTabDetails.Checked += (s, e) => SwitchDetailView("DETAILS");
            _subTabIssues.Checked += (s, e) => SwitchDetailView("ISSUES");
            _subTabLog.Checked += (s, e) => SwitchDetailView("LOG");

            _lvQueue.SelectionChanged += (s, e) => UpdateSelectedJobView();
            _speedCanvas.SizeChanged += (s, e) => RedrawSpeedGraph();

            // Azioni coda
            _btnStartQueue.Click += (s, e) => StartQueueRun(false);
            _btnSimulate.Click += (s, e) => StartQueueRun(true);
            _btnPauseResume.Click += (s, e) => TogglePause();
            _btnCancelRun.Click += (s, e) => CancelRun();
            _btnRemoveSelected.Click += (s, e) => RemoveSelectedJob();
            _btnClearDone.Click += (s, e) => ClearCompletedJobs();

            // Nuovo lavoro
            _btnPickSrcFolder.Click += (s, e) =>
            {
                string picked = Dialogs.ShowFolderBrowser(_win, _txtSource.Text, "Scegli cartella di origine", _disks);
                if (!string.IsNullOrEmpty(picked)) SetSourceFolder(picked);
            };
            _btnPickSrcFiles.Click += (s, e) => PickSourceFiles();
            _btnPickDest.Click += (s, e) =>
            {
                string picked = Dialogs.ShowFolderBrowser(_win, _txtDest.Text, "Scegli cartella di destinazione", _disks);
                if (!string.IsNullOrEmpty(picked)) { _txtDest.Text = picked; UpdateDestSpaceLabel(); }
            };
            _btnAddExtraDest.Click += (s, e) =>
            {
                string picked = Dialogs.ShowFolderBrowser(_win, _txtDest.Text, "Aggiungi una destinazione extra (multi-copia)", _disks);
                if (!string.IsNullOrEmpty(picked))
                {
                    if (!_extraDests.Contains(picked) && !string.Equals(picked, NativeStorage.CleanPath(_txtDest.Text), StringComparison.OrdinalIgnoreCase))
                    {
                        _extraDests.Add(picked);
                        RenderExtraDests();
                    }
                }
            };
            _btnSaveFavorite.Click += (s, e) => SaveCurrentFavorite();
            _txtDest.TextChanged += (s, e) => UpdateDestSpaceLabel();
            _txtSource.TextChanged += (s, e) =>
            {
                if (!_sourceIsMultiFiles)
                    _txtSourceSummary.Text = string.IsNullOrWhiteSpace(_txtSource.Text) ? "Trascina qui" : "1 percorso";
            };

            // Vincoli sicurezza UI: MOVE forza verifica, DAMAGED forza COPIA
            _rbMove.Checked += (s, e) =>
            {
                if (_rbDamaged.IsChecked == true) _rbNormal.IsChecked = true;
                _chkVerifyHash.IsChecked = true;
                _chkVerifyHash.IsEnabled = false;
            };
            _rbCopy.Checked += (s, e) => { _chkVerifyHash.IsEnabled = true; };
            _rbDamaged.Checked += (s, e) =>
            {
                if (_rbMove.IsChecked == true) _rbCopy.IsChecked = true;
                _rbMove.IsEnabled = false;
                _btnAddExtraDest.IsEnabled = false;
            };
            _rbGentle.Checked += (s, e) => { _rbMove.IsEnabled = true; _btnAddExtraDest.IsEnabled = true; };
            _rbNormal.Checked += (s, e) => { _rbMove.IsEnabled = true; _btnAddExtraDest.IsEnabled = true; };
            _rbFast.Checked += (s, e) => { _rbMove.IsEnabled = true; _btnAddExtraDest.IsEnabled = true; };

            _btnServer.Click += (s, e) => OpenNetworkServer();
            _btnToggleSendTo.Click += (s, e) => ToggleSendTo();
            _btnAddToQueue.Click += (s, e) => { if (AddFormToQueue()) { _tabTransfers.IsChecked = true; } };
            _btnRunNow.Click += (s, e) =>
            {
                if (AddFormToQueue())
                {
                    _tabTransfers.IsChecked = true;
                    StartQueueRun(false);
                }
            };

            // Verifica file
            _btnPickManifest.Click += (s, e) => PickManifestFile();
            _btnPickVerifyFolder.Click += (s, e) =>
            {
                string picked = Dialogs.ShowFolderBrowser(_win, _txtVerifyFolder.Text, "Scegli cartella da verificare", _disks);
                if (!string.IsNullOrEmpty(picked)) _txtVerifyFolder.Text = picked;
            };
            _btnRunVerify.Click += (s, e) => RunManifestVerification();
            _btnGenXxh.Click += (s, e) => RunManifestGeneration(HashKind.Xxh64);
            _btnGenSha.Click += (s, e) => RunManifestGeneration(HashKind.Sha256);
            _btnCancelVerify.Click += (s, e) => { _verifyCancel = true; };

            // Chiusura sicura
            _win.Closing += (s, e) =>
            {
                if (_isDemoMode) return;
                if (_isRunning)
                {
                    MessageBoxResult r = MessageBox.Show(_win, "C'è un trasferimento in corso. Vuoi interromperlo e chiudere?\n(I file grandi riprenderanno da dove sono rimasti)", "Trasferimento attivo", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
                    _engine.Cancel();
                }
                SaveCurrentConfig();
                try { StatePersistence.SaveQueue(_queuePath, _queue); } catch { }
                NativeStorage.SetKeepAwake(false);
            };
        }

        private void SwitchMainView(string which)
        {
            if (_viewTransfers == null) return;
            _viewTransfers.Visibility = which == "TRANSFERS" ? Visibility.Visible : Visibility.Collapsed;
            _viewNewJob.Visibility = which == "NEW" ? Visibility.Visible : Visibility.Collapsed;
            _viewVerify.Visibility = which == "VERIFY" ? Visibility.Visible : Visibility.Collapsed;
            if (which == "TRANSFERS") RedrawSpeedGraph();
        }

        private void SwitchDetailView(string which)
        {
            if (_lvFiles == null) return;
            _lvFiles.Visibility = which == "FILES" ? Visibility.Visible : Visibility.Collapsed;
            _panelDetails.Visibility = which == "DETAILS" ? Visibility.Visible : Visibility.Collapsed;
            _lvIssues.Visibility = which == "ISSUES" ? Visibility.Visible : Visibility.Collapsed;
            _txtJobLog.Visibility = which == "LOG" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void LoadState()
        {
            _cfg = StatePersistence.LoadConfig(_configPath);
            _chkKeepAwake.IsChecked = _cfg.KeepAwake;
            _chkSound.IsChecked = _cfg.PlaySound;
            _chkCreateSubfolder.IsChecked = _cfg.CreateSubfolder;
            _chkVerifyHash.IsChecked = _cfg.VerifyOnCopy;
            _chkSaveChecksums.IsChecked = _cfg.SaveChecksums;
            _chkNtfy.IsChecked = _cfg.SendNtfy;
            _txtNtfyTopic.Text = _cfg.NtfyTopic ?? "";
            if (HashFactory.Parse(_cfg.DefaultHashMode) == HashKind.Sha256) _rbSha256.IsChecked = true;
            else _rbXxh64.IsChecked = true;

            RenderFavorites();

            List<TransferJob> saved = StatePersistence.LoadQueue(_queuePath);
            for (int i = 0; i < saved.Count; i++) _queue.Add(saved[i]);
            if (_queue.Count > 0) _lvQueue.SelectedIndex = 0;
            UpdateFilterCounts();
            UpdateSelectedJobView();
        }

        private void SaveCurrentConfig()
        {
            if (_cfg == null) _cfg = AppConfig.CreateDefault();
            _cfg.KeepAwake = _chkKeepAwake.IsChecked == true;
            _cfg.PlaySound = _chkSound.IsChecked == true;
            _cfg.CreateSubfolder = _chkCreateSubfolder.IsChecked == true;
            _cfg.VerifyOnCopy = _chkVerifyHash.IsChecked == true;
            _cfg.SaveChecksums = _chkSaveChecksums.IsChecked == true;
            _cfg.SendNtfy = _chkNtfy.IsChecked == true;
            _cfg.NtfyTopic = (_txtNtfyTopic.Text ?? "").Trim();
            _cfg.DefaultHashMode = _rbSha256.IsChecked == true ? "SHA-256" : "XXH64";
            try { StatePersistence.SaveConfig(_configPath, _cfg); } catch { }
        }

        private void ApplyStartupArgs(string[] args)
        {
            if (args == null || args.Length == 0) return;
            List<string> paths = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith("--")) continue;
                string c = NativeStorage.CleanPath(args[i]);
                if (!string.IsNullOrEmpty(c) && (Directory.Exists(NativeStorage.LongPath(c)) || File.Exists(NativeStorage.LongPath(c))))
                    paths.Add(c);
            }
            if (paths.Count > 0)
            {
                HandleDroppedPaths(paths.ToArray());
                _tabNewJob.IsChecked = true;
            }
        }

        private void RefreshDisksAsync()
        {
            _txtDiskBadge.Text = "● Scansione dischi...";
            NativeStorage.GetDisksAsync().ContinueWith(t =>
            {
                if (t.IsFaulted) return;
                _win.Dispatcher.BeginInvoke(new Action(() =>
                {
                    _disks = t.Result ?? new DiskInfo[0];
                    _txtDiskBadge.Text = "● " + _disks.Length + (_disks.Length == 1 ? " disco collegato" : " dischi collegati");
                    RenderDiskCards();
                }));
            });
        }

        private void RenderDiskCards()
        {
            _panelDisks.Children.Clear();
            for (int i = 0; i < _disks.Length; i++)
            {
                DiskInfo d = _disks[i];
                Border card = new Border
                {
                    Width = 212,
                    Background = UiTheme.Brush("#0D1526"),
                    BorderBrush = UiTheme.Brush("#243247"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(11, 8, 11, 8),
                    Margin = new Thickness(0, 0, 8, 8),
                    Cursor = Cursors.Hand
                };
                StackPanel sp = new StackPanel();
                Grid top = new Grid();
                top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                top.Children.Add(new TextBlock { Text = d.TitoloBreve, FontWeight = FontWeights.Bold, FontSize = 12.5, Foreground = UiTheme.Brush("#F1F5F9"), TextTrimming = TextTrimming.CharacterEllipsis });
                TextBlock free = new TextBlock { Text = NativeStorage.FormatSize(d.Liberi), FontWeight = FontWeights.SemiBold, FontSize = 11.5, Foreground = UiTheme.Brush("#38BDF8"), Margin = new Thickness(6, 0, 0, 0) };
                Grid.SetColumn(free, 1);
                top.Children.Add(free);
                sp.Children.Add(top);

                string barColor = d.UsatoPct >= 88 ? "#EF4444" : (d.UsatoPct >= 75 ? "#F59E0B" : "#22C55E");
                Border track = new Border { Background = UiTheme.Brush("#080D18"), CornerRadius = new CornerRadius(3), Height = 6, Margin = new Thickness(0, 6, 0, 4), ClipToBounds = true };
                track.Child = new ProgressBar { Value = d.UsatoPct, Minimum = 0, Maximum = 100, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = UiTheme.Brush(barColor) };
                sp.Children.Add(track);
                sp.Children.Add(new TextBlock { Text = d.Tipo + " · " + d.Formato + " · " + d.UsatoPct.ToString("0") + "% di " + NativeStorage.FormatSize(d.Totale), FontSize = 10.5, Foreground = UiTheme.Brush("#64748B") });

                card.Child = sp;
                string drivePath = d.Nome;
                card.MouseEnter += (s, e) => { card.BorderBrush = UiTheme.Brush("#38BDF8"); card.Background = UiTheme.Brush("#132038"); };
                card.MouseLeave += (s, e) => { card.BorderBrush = UiTheme.Brush("#243247"); card.Background = UiTheme.Brush("#0D1526"); };
                card.MouseLeftButtonUp += (s, e) => { _txtDest.Text = drivePath; UpdateDestSpaceLabel(); };
                _panelDisks.Children.Add(card);
            }
        }

        private void RenderFavorites()
        {
            _panelFavorites.Children.Clear();
            if (_cfg == null) return;
            for (int i = 0; i < _cfg.Favorites.Count; i++)
            {
                FavoriteEntry fav = _cfg.Favorites[i];
                Button b = UiTheme.MakeButton("★ " + fav.Label, "#142640", "#1E3A5F", "#E0F2FE");
                b.Padding = new Thickness(12, 5, 12, 5);
                b.Margin = new Thickness(0, 0, 6, 4);
                b.FontSize = 11.5;
                b.ToolTip = fav.Path + "\n(Tasto destro per rimuovere)";
                b.Click += (s, e) => { _txtDest.Text = fav.Path; UpdateDestSpaceLabel(); };
                b.MouseRightButtonUp += (s, e) =>
                {
                    if (MessageBox.Show(_win, "Rimuovere il preferito '" + fav.Label + "'?", "Preferiti", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        _cfg.Favorites.Remove(fav);
                        SaveCurrentConfig();
                        RenderFavorites();
                    }
                };
                _panelFavorites.Children.Add(b);
            }
        }

        private void RenderExtraDests()
        {
            _panelExtraDests.Children.Clear();
            _rowExtraDests.Visibility = _extraDests.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < _extraDests.Count; i++)
            {
                string path = _extraDests[i];
                Border chip = new Border
                {
                    Background = UiTheme.Brush("#13253D"),
                    BorderBrush = UiTheme.Brush("#0284C7"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 3, 6, 3),
                    Margin = new Thickness(0, 0, 6, 4)
                };
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = "+ " + path, FontSize = 11.5, Foreground = UiTheme.Brush("#BAE6FD"), VerticalAlignment = VerticalAlignment.Center });
                Button rm = UiTheme.MakeButton("✕", "Transparent", "Transparent", "#94A3B8");
                rm.Padding = new Thickness(5, 0, 3, 0);
                rm.FontSize = 11;
                rm.Click += (s, e) => { _extraDests.Remove(path); RenderExtraDests(); };
                sp.Children.Add(rm);
                chip.Child = sp;
                _panelExtraDests.Children.Add(chip);
            }
        }

        private void SaveCurrentFavorite()
        {
            string dst = NativeStorage.CleanPath(_txtDest.Text);
            if (string.IsNullOrEmpty(dst))
            {
                MessageBox.Show(_win, "Scegli prima una cartella di destinazione da salvare.", "Preferiti", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string defName = Path.GetFileName(dst.TrimEnd('\\'));
            if (string.IsNullOrEmpty(defName)) defName = dst;
            string name = Dialogs.ShowInput(_win, "Salva preferito", "Nome breve per questa destinazione:", defName);
            if (string.IsNullOrWhiteSpace(name)) return;
            _cfg.Favorites.Add(new FavoriteEntry { Label = name, Path = dst });
            SaveCurrentConfig();
            RenderFavorites();
        }

        private void UpdateDestSpaceLabel()
        {
            string p = NativeStorage.CleanPath(_txtDest.Text);
            if (string.IsNullOrEmpty(p)) { _txtDestSpace.Text = "Liberi: —"; return; }
            long[] sp = NativeStorage.GetSpaceInfo(p);
            _txtDestSpace.Text = sp != null ? "Liberi: " + NativeStorage.FormatSize(sp[0]) : "Non raggiungibile";
            _txtDestSpace.Foreground = UiTheme.Brush(sp != null ? "#4ADE80" : "#F87171");
        }

        private void SetSourceFolder(string folder)
        {
            _pickedSourceFiles.Clear();
            _sourceIsMultiFiles = false;
            _txtSource.Text = folder;
            _txtSourceSummary.Text = "1 cartella";
        }

        private void PickSourceFiles()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Scegli uno o più file" };
            if (dlg.ShowDialog(_win) == true && dlg.FileNames.Length > 0)
            {
                HandleDroppedPaths(dlg.FileNames);
            }
        }

        private void HandleDroppedPaths(string[] paths)
        {
            List<string> dirs = new List<string>();
            List<string> files = new List<string>();
            for (int i = 0; i < paths.Length; i++)
            {
                string c = NativeStorage.CleanPath(paths[i]);
                if (string.IsNullOrEmpty(c)) continue;
                if (Directory.Exists(NativeStorage.LongPath(c))) dirs.Add(c);
                else if (File.Exists(NativeStorage.LongPath(c))) files.Add(c);
            }

            if (dirs.Count == 1 && files.Count == 0)
            {
                SetSourceFolder(dirs[0]);
                return;
            }
            if (dirs.Count == 0 && files.Count > 0)
            {
                _pickedSourceFiles.Clear();
                _pickedSourceFiles.AddRange(files);
                _sourceIsMultiFiles = true;
                _txtSource.Text = files.Count == 1 ? files[0] : (files.Count + " file selezionati da " + Path.GetDirectoryName(files[0]));
                _txtSourceSummary.Text = files.Count == 1 ? "1 file" : (files.Count + " file");
                return;
            }
            if (dirs.Count > 1 || (dirs.Count > 0 && files.Count > 0))
            {
                _pickedSourceFiles.Clear();
                _pickedSourceFiles.AddRange(dirs);
                _pickedSourceFiles.AddRange(files);
                _sourceIsMultiFiles = true;
                _txtSource.Text = _pickedSourceFiles.Count + " elementi trascinati (cartelle e file)";
                _txtSourceSummary.Text = _pickedSourceFiles.Count + " elementi";
            }
        }

        private bool AddFormToQueue()
        {
            string dstBase = NativeStorage.CleanPath(_txtDest.Text);
            if (string.IsNullOrEmpty(dstBase))
            {
                MessageBox.Show(_win, "Scegli prima una destinazione valida.", "Destinazione mancante", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            string[] excludes;
            string excErr;
            if (!NativeStorage.ParseExclusions(_txtEscludi.Text, out excludes, out excErr))
            {
                MessageBox.Show(_win, excErr, "Esclusioni non valide", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            string speed = _rbGentle.IsChecked == true ? "GENTLE"
                         : _rbFast.IsChecked == true ? "FAST"
                         : _rbDamaged.IsChecked == true ? "DAMAGED" : "NORMAL";
            string op = (_rbMove.IsChecked == true && speed != "DAMAGED") ? "MOVE" : "COPY";
            bool verify = _chkVerifyHash.IsChecked == true || op == "MOVE";
            HashKind hashKind = _rbSha256.IsChecked == true ? HashKind.Sha256 : HashKind.Xxh64;
            bool saveChecks = _chkSaveChecksums.IsChecked == true;
            bool createSub = _chkCreateSubfolder.IsChecked == true;

            List<TransferJob> toAdd = new List<TransferJob>();

            if (_sourceIsMultiFiles && _pickedSourceFiles.Count > 0)
            {
                // Raggruppa i file per cartella padre e aggiungi ogni cartella come lavoro Folder
                Dictionary<string, List<string>> filesByDir = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < _pickedSourceFiles.Count; i++)
                {
                    string item = _pickedSourceFiles[i];
                    if (Directory.Exists(NativeStorage.LongPath(item)))
                    {
                        TransferJob fj = BuildFolderJob(item, dstBase, createSub, op, speed, verify, hashKind, saveChecks, excludes);
                        if (fj == null) return false;
                        toAdd.Add(fj);
                    }
                    else if (File.Exists(NativeStorage.LongPath(item)))
                    {
                        string par = Path.GetDirectoryName(item);
                        string leaf = Path.GetFileName(item);
                        if (!filesByDir.ContainsKey(par)) filesByDir[par] = new List<string>();
                        filesByDir[par].Add(leaf);
                    }
                }
                foreach (KeyValuePair<string, List<string>> kv in filesByDir)
                {
                    string err = NativeStorage.ValidatePair(kv.Key, dstBase, op, true);
                    if (!string.IsNullOrEmpty(err)) { MessageBox.Show(_win, err, "Controllo sicurezza", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
                    TransferJob j = new TransferJob
                    {
                        Kind = "Files",
                        SourcePath = kv.Key,
                        DestPath = dstBase,
                        OpMode = op,
                        SpeedMode = speed,
                        VerifyHash = verify,
                        HashMode = hashKind,
                        SaveChecksums = saveChecks
                    };
                    j.FileNames.AddRange(kv.Value);
                    if (speed != "DAMAGED")
                    {
                        for (int e = 0; e < _extraDests.Count; e++)
                        {
                            string eErr = NativeStorage.ValidatePair(kv.Key, _extraDests[e], op, true);
                            if (!string.IsNullOrEmpty(eErr)) { MessageBox.Show(_win, eErr, "Destinazione extra", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
                            j.ExtraDestPaths.Add(_extraDests[e]);
                        }
                    }
                    toAdd.Add(j);
                }
            }
            else
            {
                string src = NativeStorage.CleanPath(_txtSource.Text);
                if (string.IsNullOrEmpty(src))
                {
                    MessageBox.Show(_win, "Scegli o trascina prima file o cartelle di origine.", "Origine mancante", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
                if (File.Exists(NativeStorage.LongPath(src)))
                {
                    string par = Path.GetDirectoryName(src);
                    string err = NativeStorage.ValidatePair(par, dstBase, op, true);
                    if (!string.IsNullOrEmpty(err)) { MessageBox.Show(_win, err, "Controllo sicurezza", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }
                    TransferJob j = new TransferJob
                    {
                        Kind = "Files", SourcePath = par, DestPath = dstBase, OpMode = op, SpeedMode = speed,
                        VerifyHash = verify, HashMode = hashKind, SaveChecksums = saveChecks
                    };
                    j.FileNames.Add(Path.GetFileName(src));
                    if (speed != "DAMAGED") j.ExtraDestPaths.AddRange(_extraDests);
                    toAdd.Add(j);
                }
                else if (Directory.Exists(NativeStorage.LongPath(src)))
                {
                    TransferJob fj = BuildFolderJob(src, dstBase, createSub, op, speed, verify, hashKind, saveChecks, excludes);
                    if (fj == null) return false;
                    toAdd.Add(fj);
                }
                else
                {
                    MessageBox.Show(_win, "L'origine indicata non esiste:\n" + src, "Origine non trovata", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
            }

            for (int i = 0; i < toAdd.Count; i++) _queue.Add(toAdd[i]);
            if (toAdd.Count > 0) _lvQueue.SelectedItem = toAdd[toAdd.Count - 1];
            StatePersistence.SaveQueue(_queuePath, _queue);
            SaveCurrentConfig();
            UpdateFilterCounts();
            UpdateSelectedJobView();
            return toAdd.Count > 0;
        }

        private TransferJob BuildFolderJob(string src, string dstBase, bool createSub, string op, string speed, bool verify, HashKind hashKind, bool saveChecks, string[] excludes)
        {
            Func<string, string> resolveDest = (baseD) =>
            {
                if (!createSub || NativeStorage.IsRoot(src)) return baseD;
                string leaf = Path.GetFileName(src.TrimEnd('\\'));
                if (string.IsNullOrEmpty(leaf)) return baseD;
                string existingLeaf = Path.GetFileName(baseD.TrimEnd('\\'));
                if (string.Equals(existingLeaf, leaf, StringComparison.OrdinalIgnoreCase)) return baseD;
                return NativeStorage.CombinePath(baseD, leaf);
            };

            string finalDst = resolveDest(dstBase);
            string err = NativeStorage.ValidatePair(src, finalDst, op, false);
            if (!string.IsNullOrEmpty(err))
            {
                MessageBox.Show(_win, err, "Controllo sicurezza", MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }

            TransferJob j = new TransferJob
            {
                Kind = "Folder",
                SourcePath = src,
                DestPath = finalDst,
                OpMode = op,
                SpeedMode = speed,
                VerifyHash = verify,
                HashMode = hashKind,
                SaveChecksums = saveChecks
            };
            j.Escludi.AddRange(excludes);

            if (speed != "DAMAGED")
            {
                for (int e = 0; e < _extraDests.Count; e++)
                {
                    string extraFinal = resolveDest(_extraDests[e]);
                    string eErr = NativeStorage.ValidatePair(src, extraFinal, op, false);
                    if (!string.IsNullOrEmpty(eErr))
                    {
                        MessageBox.Show(_win, eErr, "Destinazione extra non valida", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return null;
                    }
                    j.ExtraDestPaths.Add(extraFinal);
                }
            }
            return j;
        }

        private void SetQueueFilter(string filter)
        {
            _activeFilter = filter;
            ICollectionView view = CollectionViewSource.GetDefaultView(_queue);
            if (view == null) return;
            view.Filter = (obj) =>
            {
                TransferJob j = obj as TransferJob;
                if (j == null) return false;
                if (_activeFilter == "ACTIVE") return j.IsActive || j.Stato == "In attesa";
                if (_activeFilter == "ATTENTION") return j.NeedsAttention;
                if (_activeFilter == "DONE") return j.IsCompleted;
                return true;
            };
            view.Refresh();
        }

        private void UpdateFilterCounts()
        {
            int all = _queue.Count, active = 0, attn = 0, done = 0;
            for (int i = 0; i < _queue.Count; i++)
            {
                TransferJob j = _queue[i];
                if (j.IsCompleted) done++;
                else active++;
                if (j.NeedsAttention) attn++;
            }
            _fltAll.Content = "Tutti " + all;
            _fltActive.Content = "Attivi " + active;
            _fltAttention.Content = "Serve attenzione " + attn;
            _fltDone.Content = "Completati " + done;
            _emptyQueueHint.Visibility = _queue.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _txtFooterStatus.Text = all == 0 ? "Coda vuota" : string.Format("{0} in coda · {1} completati", all, done);
        }

        private void UpdateSelectedJobView()
        {
            TransferJob j = _lvQueue.SelectedItem as TransferJob;
            if (j == null && _queue.Count > 0) j = _activeJob ?? _queue[0];
            if (j == null)
            {
                _txtSelFrom.Text = "Seleziona o aggiungi un trasferimento";
                _txtSelTo.Text = "—";
                _txtSelSpaceAfter.Text = "";
                _txtSelTechBadge.Text = "Pronto";
                _lvFiles.ItemsSource = null;
                _lvIssues.ItemsSource = null;
                _txtJobDetails.Text = "";
                _txtJobLog.Text = "";
                _txtDetailMeta.Text = "";
                RedrawSpeedGraph();
                return;
            }

            _txtSelFrom.Text = j.OrigineLabel;
            _txtSelTo.Text = j.DestLabel;
            _txtSelSpaceAfter.Text = j.SpaceAfterText;
            int streams = j.SpeedMode == "FAST" ? 4 : 1;
            _txtSelTechBadge.Text = j.SpeedModeLabel + " (" + streams + (streams == 1 ? " flusso" : " flussi") + ") · "
                + HashFactory.Label(j.HashMode) + (j.VerifyHash || j.OpMode == "MOVE" ? " verificato" : "");

            _lvFiles.ItemsSource = j.Files;
            List<FileTransferView> issues = new List<FileTransferView>();
            for (int i = 0; i < j.Files.Count; i++)
                if (j.Files[i].NeedsAttention) issues.Add(j.Files[i]);
            _lvIssues.ItemsSource = issues;
            _txtDetailMeta.Text = j.Files.Count > 0
                ? string.Format("{0} file · {1} avvisi", j.Files.Count, issues.Count)
                : "";

            StringBuilder det = new StringBuilder();
            det.AppendLine("Azione: " + j.AzioneLabel + "  (" + j.SpeedModeLabel + ")");
            det.AppendLine("Origine: " + j.OrigineLabel);
            List<string> dests = j.AllDestinations();
            for (int d = 0; d < dests.Count; d++)
                det.AppendLine((d == 0 ? "Destinazione: " : "Destinazione extra #" + d + ": ") + dests[d]);
            det.AppendLine("Verifica integrità: " + (j.VerifyHash || j.OpMode == "MOVE" ? "Attiva (" + HashFactory.Label(j.HashMode) + " su disco)" : "Hash al volo senza rilettura"));
            if (j.Escludi.Count > 0) det.AppendLine("Esclusioni: " + string.Join("; ", j.Escludi.ToArray()));
            if (!string.IsNullOrEmpty(j.SummaryText)) det.AppendLine("\nEsito:\n" + j.SummaryText);
            _txtJobDetails.Text = det.ToString();
            _txtJobLog.Text = string.Join(Environment.NewLine, new List<string>(j.LogLines).ToArray());

            RedrawSpeedGraph();
        }

        private void RedrawSpeedGraph()
        {
            _speedCanvas.Children.Clear();
            TransferJob j = _activeJob ?? (_lvQueue.SelectedItem as TransferJob);
            if (j == null || j.SpeedHistoryMBs.Count < 2)
            {
                _txtGraphWatermark.Visibility = Visibility.Visible;
                return;
            }
            _txtGraphWatermark.Visibility = Visibility.Collapsed;

            double w = _speedCanvas.ActualWidth;
            double h = _speedCanvas.ActualHeight;
            if (w < 20 || h < 16) return;

            List<double> pts = j.SpeedHistoryMBs;
            double maxVal = 1.0;
            for (int i = 0; i < pts.Count; i++) if (pts[i] > maxVal) maxVal = pts[i];
            maxVal *= 1.15;

            // Griglia orizzontale leggera
            for (int g = 1; g <= 2; g++)
            {
                double gy = h * g / 3.0;
                System.Windows.Shapes.Line gridLine = new System.Windows.Shapes.Line { X1 = 0, X2 = w, Y1 = gy, Y2 = gy, Stroke = UiTheme.Brush("#172033"), StrokeThickness = 1 };
                _speedCanvas.Children.Add(gridLine);
            }

            PointCollection linePts = new PointCollection();
            PointCollection areaPts = new PointCollection();
            areaPts.Add(new Point(0, h));

            int maxSlots = Math.Max(60, pts.Count);
            double dx = w / (maxSlots - 1);
            int startIdx = pts.Count > maxSlots ? pts.Count - maxSlots : 0;
            int count = pts.Count - startIdx;

            for (int i = 0; i < count; i++)
            {
                double x = i * dx;
                double val = pts[startIdx + i];
                double y = h - (val / maxVal) * (h - 8) - 2;
                if (y < 2) y = 2;
                if (y > h - 1) y = h - 1;
                linePts.Add(new Point(x, y));
                areaPts.Add(new Point(x, y));
            }
            areaPts.Add(new Point((count - 1) * dx, h));

            LinearGradientBrush fill = new LinearGradientBrush(
                Color.FromArgb(110, 56, 189, 248),
                Color.FromArgb(8, 56, 189, 248),
                new Point(0.5, 0), new Point(0.5, 1));
            fill.Freeze();

            System.Windows.Shapes.Polygon area = new System.Windows.Shapes.Polygon { Points = areaPts, Fill = fill };
            System.Windows.Shapes.Polyline line = new System.Windows.Shapes.Polyline
            {
                Points = linePts,
                Stroke = UiTheme.Brush("#38BDF8"),
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round
            };
            _speedCanvas.Children.Add(area);
            _speedCanvas.Children.Add(line);
        }

        private async void StartQueueRun(bool dryRunOnly)
        {
            if (_isRunning) return;
            List<TransferJob> pending = new List<TransferJob>();
            for (int i = 0; i < _queue.Count; i++)
                if (!_queue[i].IsCompleted) pending.Add(_queue[i]);

            if (pending.Count == 0)
            {
                MessageBox.Show(_win, "Non ci sono lavori da eseguire nella coda.", "Coda vuota", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _txtLiveHeadline.Text = "Analisi file e spazio in corso...";
            _btnStartQueue.IsEnabled = false;
            _btnSimulate.IsEnabled = false;

            Dictionary<string, TransferPlan> plans = new Dictionary<string, TransferPlan>();
            ProgressTracker scanProg = new ProgressTracker();

            await Task.Run(() =>
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    TransferJob j = pending[i];
                    TransferPlan p = NativeStorage.AnalyzePlan(
                        j.SourcePath, j.DestPath,
                        j.ExtraDestPaths.ToArray(),
                        j.Kind == "Files" ? j.FileNames.ToArray() : null,
                        j.Escludi.ToArray(),
                        scanProg);
                    plans[j.Id] = p;
                }
            });

            _btnStartQueue.IsEnabled = true;
            _btnSimulate.IsEnabled = true;

            for (int i = 0; i < pending.Count; i++)
            {
                TransferJob j = pending[i];
                TransferPlan p = plans[j.Id];
                j.BytesTotal = p.PesoTotale;
                j.FilesTotal = p.Voci.Count;
                long[] sp = NativeStorage.GetSpaceInfo(j.DestPath);
                if (sp != null)
                {
                    long need = p.SpazioServe(sp[2], j.Conflitti == "SOSTITUISCI");
                    long after = Math.Max(0L, sp[0] - need);
                    j.SpaceAfterText = "· " + NativeStorage.FormatSize(sp[0]) + " liberi, " + NativeStorage.FormatSize(after) + " dopo questa copia";
                }
            }
            UpdateSelectedJobView();

            bool proceed = Dialogs.ShowSummary(_win, pending, plans, _damagedPath, dryRunOnly);
            if (!proceed || dryRunOnly)
            {
                _txtLiveHeadline.Text = dryRunOnly ? "Simulazione completata (nessun file modificato)." : "Avvio annullato dal riepilogo.";
                return;
            }

            // Avvia esecuzione reale in background
            _isRunning = true;
            _peakSpeedMBs = 0;
            SetRunningButtons(true);
            if (_chkKeepAwake.IsChecked == true) NativeStorage.SetKeepAwake(true);

            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            string reportFile = Path.Combine(_logsDir, "resoconto_" + stamp + ".txt");

            int okJobs = 0, warnJobs = 0, errJobs = 0;
            bool stoppedEarly = false;

            await Task.Run(() =>
            {
                for (int idx = 0; idx < pending.Count; idx++)
                {
                    if (_engine.IsCancelRequested) { stoppedEarly = true; break; }
                    TransferJob job = pending[idx];
                    TransferPlan plan = plans[job.Id];
                    _activeJob = job;

                    Dictionary<string, FileTransferView> fileMap = new Dictionary<string, FileTransferView>(StringComparer.OrdinalIgnoreCase);

                    _win.Dispatcher.Invoke(new Action(() =>
                    {
                        job.Stato = "In corso...";
                        job.NeedsAttention = false;
                        job.SpeedHistoryMBs.Clear();
                        job.Files.Clear();
                        job.LogLines.Clear();
                        job.FilesDone = 0;
                        job.FilesTotal = plan.Voci.Count;
                        for (int k = 0; k < plan.Voci.Count; k++)
                        {
                            FileTransferView fv = new FileTransferView { RelPath = plan.Voci[k].Rel, Size = plan.Voci[k].Len };
                            fileMap[plan.Voci[k].Rel] = fv;
                            job.Files.Add(fv);
                        }
                        _lvQueue.SelectedItem = job;
                        UpdateSelectedJobView();
                    }));

                    TransferCallbacks cb = new TransferCallbacks();
                    DateTime lastUiTick = DateTime.MinValue;

                    cb.OnFileUpdate = (entry, copied, status, hash, note) =>
                    {
                        FileTransferView fv;
                        if (!fileMap.TryGetValue(entry.Rel, out fv)) return;
                        bool isTerminal = status == "Verificato" || status == "Copiato" || status == "Già presente" || status == "Saltato" || status == "Illeggibile" || status == "Errore";
                        DateTime now = DateTime.UtcNow;
                        if (!isTerminal && (now - lastUiTick).TotalMilliseconds < 120) return;
                        lastUiTick = now;

                        _win.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            fv.Copied = copied;
                            fv.Status = status;
                            if (!string.IsNullOrEmpty(hash)) fv.Checksum = hash;
                            if (!string.IsNullOrEmpty(note)) fv.Note = note;
                            fv.NeedsAttention = status == "Errore" || status == "Illeggibile" || status == "Saltato";
                            if (fv.NeedsAttention) job.NeedsAttention = true;
                            if (isTerminal)
                            {
                                int doneCount = 0;
                                for (int c = 0; c < job.Files.Count; c++)
                                {
                                    string st = job.Files[c].Status;
                                    if (st == "Verificato" || st == "Copiato" || st == "Già presente" || st == "Saltato" || st == "Illeggibile" || st == "Errore")
                                        doneCount++;
                                }
                                job.FilesDone = doneCount;
                            }
                        }));
                    };

                    cb.OnLogLine = (msg) =>
                    {
                        _win.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            job.LogLines.Add("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg);
                            if (_lvQueue.SelectedItem == job)
                                _txtJobLog.Text = string.Join(Environment.NewLine, new List<string>(job.LogLines).ToArray());
                        }));
                    };

                    cb.OnProgress = (bytesDone, bytesTotal, bps, curFile) =>
                    {
                        double mbs = bps / (1024.0 * 1024.0);
                        if (mbs > _peakSpeedMBs) _peakSpeedMBs = mbs;
                        double pct = bytesTotal > 0 ? Math.Min(100.0, bytesDone * 100.0 / bytesTotal) : 0;
                        double etaSec = bps > 100 ? Math.Max(0, (bytesTotal - bytesDone) / bps) : -1;

                        _win.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            job.BytesDone = bytesDone;
                            job.ProgressPct = pct;
                            job.SpeedText = _engine.IsPaused ? "Pausa" : NativeStorage.FormatSpeed(bps);
                            job.EtaText = _engine.IsPaused ? "—" : NativeStorage.FormatEta(etaSec);
                            job.SpeedHistoryMBs.Add(mbs);
                            if (job.SpeedHistoryMBs.Count > 120) job.SpeedHistoryMBs.RemoveAt(0);

                            _txtLiveHeadline.Text = string.Format("{0:0}%  ·  {1} di {2}  ·  {3}  ·  {4}",
                                pct, NativeStorage.FormatSize(bytesDone), NativeStorage.FormatSize(bytesTotal),
                                _engine.IsPaused ? "IN PAUSA" : NativeStorage.FormatSpeed(bps),
                                string.IsNullOrEmpty(curFile) ? job.NameLabel : curFile);
                            _txtLivePeak.Text = string.Format("Picco: {0:N1} MB/s", _peakSpeedMBs);
                            RedrawSpeedGraph();
                        }));
                    };

                    TransferResult res = _engine.ExecuteJob(job, plan, reportFile, _damagedPath, cb);

                    _win.Dispatcher.Invoke(new Action(() =>
                    {
                        job.LastOutcome = res.Esito;
                        job.Stato = res.Stato;
                        job.SummaryText = res.Testo;
                        job.SpeedText = "—";
                        job.EtaText = res.Esito == "OK" ? "Fatto" : "—";
                        if (res.Esito == "OK" || res.Esito == "AVVISI") job.ProgressPct = 100;
                        if (res.Esito == "ERRORE" || res.Esito == "AVVISI" || res.Esito == "SCOLLEGATO") job.NeedsAttention = true;
                        StatePersistence.SaveQueue(_queuePath, _queue);
                        UpdateFilterCounts();
                        UpdateSelectedJobView();
                    }));

                    if (res.Esito == "OK") okJobs++;
                    else if (res.Esito == "AVVISI") warnJobs++;
                    else errJobs++;

                    if (res.Esito == "ANNULLATO" || res.Esito == "SCOLLEGATO") { stoppedEarly = true; break; }
                }
            });

            _activeJob = null;
            _isRunning = false;
            SetRunningButtons(false);
            NativeStorage.SetKeepAwake(false);
            RefreshDisksAsync();

            _txtLiveHeadline.Text = stoppedEarly
                ? "Trasferimento interrotto. Premi Avvia coda per riprendere."
                : string.Format("Coda conclusa: {0} ok, {1} con avvisi, {2} errori.", okJobs, warnJobs, errJobs);

            if (_chkSound.IsChecked == true && !stoppedEarly)
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
            }

            if (_chkNtfy.IsChecked == true && !string.IsNullOrWhiteSpace(_txtNtfyTopic.Text))
            {
                string topic = _txtNtfyTopic.Text.Trim();
                string msg = string.Format("Completati: {0}, avvisi: {1}, errori: {2}", okJobs, warnJobs, errJobs);
                string tag = errJobs > 0 ? "warning" : "white_check_mark";
                ThreadPool.QueueUserWorkItem(_ => TransferEngine.SendNtfyNumericOnly(topic, "Trasferisci Ovunque", msg, tag));
            }

            // Azione fine coda (Sospendi / Spegni)
            int afterIdx = _cmbAfter.SelectedIndex;
            if (!stoppedEarly && errJobs == 0 && afterIdx > 0)
            {
                string mode = afterIdx == 2 ? "SHUTDOWN" : "SLEEP";
                if (Dialogs.ShowCountdown(_win, mode) == "EXECUTE")
                {
                    try
                    {
                        if (mode == "SHUTDOWN") Process.Start("shutdown.exe", "/s /t 5");
                        else System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false);
                    }
                    catch { }
                }
            }
        }

        private void SetRunningButtons(bool running)
        {
            _btnStartQueue.IsEnabled = !running;
            _btnSimulate.IsEnabled = !running;
            _btnRunNow.IsEnabled = !running;
            _btnPauseResume.IsEnabled = running;
            _btnPauseResume.Content = "Pausa";
            _btnCancelRun.IsEnabled = running;
        }

        private void TogglePause()
        {
            if (!_isRunning) return;
            if (_engine.IsPaused)
            {
                _engine.Resume();
                _btnPauseResume.Content = "Pausa";
                if (_activeJob != null) _activeJob.Stato = "In corso...";
            }
            else
            {
                _engine.Pause();
                _btnPauseResume.Content = "Riprendi";
                if (_activeJob != null) _activeJob.Stato = "In pausa";
            }
        }

        private void CancelRun()
        {
            if (!_isRunning) return;
            _engine.Cancel();
            _btnCancelRun.IsEnabled = false;
            _btnPauseResume.IsEnabled = false;
            _txtLiveHeadline.Text = "Interruzione in corso...";
        }

        private void RemoveSelectedJob()
        {
            if (_isRunning) return;
            TransferJob j = _lvQueue.SelectedItem as TransferJob;
            if (j == null) return;
            _queue.Remove(j);
            StatePersistence.SaveQueue(_queuePath, _queue);
            UpdateFilterCounts();
            UpdateSelectedJobView();
        }

        private void ClearCompletedJobs()
        {
            for (int i = _queue.Count - 1; i >= 0; i--)
                if (_queue[i].IsCompleted) _queue.RemoveAt(i);
            StatePersistence.SaveQueue(_queuePath, _queue);
            UpdateFilterCounts();
            UpdateSelectedJobView();
        }

        private void OpenNetworkServer()
        {
            string srv = (_txtServer.Text ?? "").Trim().TrimStart('\\');
            if (string.IsNullOrEmpty(srv))
            {
                MessageBox.Show(_win, "Scrivi il nome o l'indirizzo IP del server (es. NAS oppure 192.168.1.50).", "Server di rete", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try { Process.Start("explorer.exe", "\\\\" + srv); }
            catch (Exception ex) { MessageBox.Show(_win, "Impossibile aprire il server:\n" + ex.Message, "Errore", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void OpenLogsFolder()
        {
            try
            {
                if (!Directory.Exists(_logsDir)) Directory.CreateDirectory(_logsDir);
                Process.Start("explorer.exe", _logsDir);
            }
            catch { }
        }

        private void RefreshSendToStatus()
        {
            bool inst = NativeStorage.IsSendToInstalled();
            _btnToggleSendTo.Content = inst ? "Rimuovi da 'Invia a' di Windows" : "Aggiungi a 'Invia a' di Esplora File";
            _txtSendToStatus.Text = inst ? "Attivo nel menu tasto destro → Invia a" : "Non attivo (puoi aggiungerlo senza toccare il registro)";
        }

        private void ToggleSendTo()
        {
            try
            {
                bool inst = NativeStorage.IsSendToInstalled();
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                NativeStorage.SetSendToInstalled(!inst, exe);
                RefreshSendToStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(_win, "Non riesco ad aggiornare 'Invia a':\n" + ex.Message, "Menu Windows", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ==================== SCHEDA VERIFICA CHECKSUM ====================
        private void PickManifestFile()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Scegli file elenco checksum",
                Filter = "Elenchi checksum (*.xxh64;*.sha256)|*.xxh64;*.sha256|Tutti i file (*.*)|*.*"
            };
            if (dlg.ShowDialog(_win) == true)
            {
                _txtVerifyManifest.Text = dlg.FileName;
                if (string.IsNullOrWhiteSpace(_txtVerifyFolder.Text))
                    _txtVerifyFolder.Text = Path.GetDirectoryName(dlg.FileName);
            }
        }

        private async void RunManifestVerification()
        {
            if (_isVerifying) return;
            string mf = NativeStorage.CleanPath(_txtVerifyManifest.Text);
            if (string.IsNullOrEmpty(mf) || !File.Exists(NativeStorage.LongPath(mf)))
            {
                MessageBox.Show(_win, "Scegli un file elenco checksum (.xxh64 o .sha256) valido.", "Verifica", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string folder = NativeStorage.CleanPath(_txtVerifyFolder.Text);
            if (string.IsNullOrEmpty(folder)) folder = Path.GetDirectoryName(mf);

            _isVerifying = true;
            _verifyCancel = false;
            _btnRunVerify.IsEnabled = false;
            _btnGenXxh.IsEnabled = false;
            _btnGenSha.IsEnabled = false;
            _btnCancelVerify.IsEnabled = true;
            _pbVerify.Value = 0;
            _lvVerify.ItemsSource = null;

            List<ChecksumRecord> results = await Task.Run(() =>
                ChecksumManifest.VerifyManifest(mf, folder, () => _verifyCancel, (idx, tot, rel) =>
                {
                    _win.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _pbVerify.Value = tot > 0 ? idx * 100.0 / tot : 0;
                        _txtVerifyStatus.Text = string.Format("Controllo {0}/{1}: {2}", idx, tot, rel);
                    }));
                }, null));

            int ok = 0, bad = 0, miss = 0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].Status == "OK") ok++;
                else if (results[i].Status == "MANCANTE") miss++;
                else if (results[i].Status == "MODIFICATO" || results[i].Status == "ERRORE") bad++;
            }
            _lvVerify.ItemsSource = results;
            _pbVerify.Value = _verifyCancel ? _pbVerify.Value : 100;
            _txtVerifyStatus.Text = _verifyCancel
                ? "Verifica interrotta."
                : string.Format("Verifica completata: {0} integri, {1} modificati/errori, {2} mancanti.", ok, bad, miss);

            _isVerifying = false;
            _btnRunVerify.IsEnabled = true;
            _btnGenXxh.IsEnabled = true;
            _btnGenSha.IsEnabled = true;
            _btnCancelVerify.IsEnabled = false;
        }

        private async void RunManifestGeneration(HashKind kind)
        {
            if (_isVerifying) return;
            string folder = NativeStorage.CleanPath(_txtVerifyFolder.Text);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(NativeStorage.LongPath(folder)))
            {
                MessageBox.Show(_win, "Scegli una cartella valida da cui creare l'elenco checksum.", "Genera elenco", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string outPath = NativeStorage.CombinePath(folder, "checksums_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + HashFactory.Extension(kind));

            _isVerifying = true;
            _verifyCancel = false;
            _btnRunVerify.IsEnabled = false;
            _btnGenXxh.IsEnabled = false;
            _btnGenSha.IsEnabled = false;
            _btnCancelVerify.IsEnabled = true;
            _pbVerify.Value = 0;
            _lvVerify.ItemsSource = null;

            List<ChecksumRecord> results = await Task.Run(() =>
                ChecksumManifest.GenerateForFolder(folder, kind, outPath, () => _verifyCancel, (idx, tot, rel) =>
                {
                    _win.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _pbVerify.Value = tot > 0 ? idx * 100.0 / tot : 0;
                        _txtVerifyStatus.Text = string.Format("Calcolo {0} ({1}/{2}): {3}", HashFactory.Label(kind), idx, tot, rel);
                    }));
                }, null));

            _lvVerify.ItemsSource = results;
            _pbVerify.Value = _verifyCancel ? _pbVerify.Value : 100;
            if (!_verifyCancel)
            {
                _txtVerifyManifest.Text = outPath;
                _txtVerifyStatus.Text = string.Format("Creato elenco {0} ({1} file): {2}", HashFactory.Label(kind), results.Count, Path.GetFileName(outPath));
            }
            else
            {
                _txtVerifyStatus.Text = "Creazione elenco interrotta.";
            }

            _isVerifying = false;
            _btnRunVerify.IsEnabled = true;
            _btnGenXxh.IsEnabled = true;
            _btnGenSha.IsEnabled = true;
            _btnCancelVerify.IsEnabled = false;
        }

        // ==================== DEMO RENDER PER SCREENSHOT PULITI (NESSUN DATO REALE) ====================
        public void PopulateDemoForScreenshots()
        {
            _queue.Clear();

            TransferJob j1 = new TransferJob
            {
                Kind = "Folder",
                SourcePath = @"D:\Video\Vacanze_2026",
                DestPath = @"E:\Backup_USB\Vacanze_2026",
                OpMode = "COPY",
                SpeedMode = "FAST",
                VerifyHash = true,
                HashMode = HashKind.Xxh64,
                SaveChecksums = true,
                Stato = "In corso...",
                ProgressPct = 68,
                SpeedText = "412,6 MB/s",
                EtaText = "14 s",
                FilesDone = 24,
                FilesTotal = 36,
                BytesDone = 5320000000L,
                BytesTotal = 7820000000L,
                SpaceAfterText = "· 1,42 TB liberi, 1,41 TB dopo questa copia"
            };
            j1.ExtraDestPaths.Add(@"V:\NAS_Archivio\Vacanze_2026");
            double[] demoSpeeds = new double[]
            {
                120, 260, 340, 385, 410, 405, 422, 398, 415, 430, 425, 418,
                390, 408, 438, 445, 432, 419, 427, 436, 441, 429, 415, 412,
                404, 421, 435, 428, 419, 412.6
            };
            for (int i = 0; i < demoSpeeds.Length; i++) j1.SpeedHistoryMBs.Add(demoSpeeds[i]);

            j1.Files.Add(new FileTransferView { RelPath = @"Clip_014_4K.mp4", Size = 684000000L, Copied = 465000000L, Status = "In copia" });
            j1.Files.Add(new FileTransferView { RelPath = @"Clip_015_4K.mp4", Size = 512000000L, Copied = 307000000L, Status = "In copia" });
            j1.Files.Add(new FileTransferView { RelPath = @"Clip_013_4K.mp4", Size = 490000000L, Copied = 490000000L, Status = "Verifica", Checksum = "7a4e19c0f38b21d4" });
            j1.Files.Add(new FileTransferView { RelPath = @"Clip_012_4K.mp4", Size = 538000000L, Copied = 538000000L, Status = "Verificato", Checksum = "c82b90a15f4e62d0" });
            j1.Files.Add(new FileTransferView { RelPath = @"Clip_011_4K.mp4", Size = 421000000L, Copied = 421000000L, Status = "Verificato", Checksum = "1f93d048e2a7c519" });
            j1.Files.Add(new FileTransferView { RelPath = @"Foto\Panorama_001.jpg", Size = 14800000L, Copied = 14800000L, Status = "Verificato", Checksum = "9b21e840d5c3a671" });

            TransferJob j2 = new TransferJob
            {
                Kind = "Folder",
                SourcePath = @"D:\Documenti\Progetti",
                DestPath = @"V:\NAS_Archivio\Progetti",
                OpMode = "MOVE",
                SpeedMode = "NORMAL",
                VerifyHash = true,
                HashMode = HashKind.Sha256,
                Stato = "Verificato",
                ProgressPct = 100,
                SpeedText = "—",
                EtaText = "Fatto",
                FilesDone = 142,
                FilesTotal = 142,
                BytesDone = 1970000000L,
                BytesTotal = 1970000000L,
                SummaryText = "142 copiati e verificati (SHA-256), 142 originali tolti."
            };

            TransferJob j3 = new TransferJob
            {
                Kind = "Folder",
                SourcePath = @"F:\Vecchio_HDD\Archivio_Foto",
                DestPath = @"E:\Backup_USB\Recupero_Foto",
                OpMode = "COPY",
                SpeedMode = "DAMAGED",
                VerifyHash = false,
                HashMode = HashKind.Xxh64,
                Stato = "Completato, illeggibili: 2",
                ProgressPct = 100,
                SpeedText = "—",
                EtaText = "Fatto",
                FilesDone = 820,
                FilesTotal = 820,
                BytesDone = 4180000000L,
                BytesTotal = 4180000000L,
                NeedsAttention = true
            };

            _queue.Add(j1);
            _queue.Add(j2);
            _queue.Add(j3);
            _activeJob = j1;
            _lvQueue.SelectedItem = j1;
            _txtDiskBadge.Text = "● 5 dischi collegati";
            _txtLiveHeadline.Text = "68%  ·  4,95 GB di 7,28 GB  ·  412,6 MB/s  ·  Clip_014_4K.mp4";
            _txtLivePeak.Text = "Picco: 445,0 MB/s";
            _btnPauseResume.IsEnabled = true;
            _btnCancelRun.IsEnabled = true;

            // Popola anche i dischi demo e Nuovo lavoro per il secondo screenshot
            _disks = new DiskInfo[]
            {
                new DiskInfo { Nome = "C:\\", Etichetta = "Sistema", Tipo = "Disco", Formato = "NTFS", Liberi = 245000000000L, Totale = 512000000000L, UsatoPct = 52 },
                new DiskInfo { Nome = "D:\\", Etichetta = "Archivio", Tipo = "Disco", Formato = "NTFS", Liberi = 657000000000L, Totale = 1099511627776L, UsatoPct = 40 },
                new DiskInfo { Nome = "E:\\", Etichetta = "Backup USB", Tipo = "USB", Formato = "exFAT", Liberi = 1524000000000L, Totale = 2199023255552L, UsatoPct = 31 },
                new DiskInfo { Nome = "V:\\", Etichetta = "NAS Media", Tipo = "Rete", Formato = "NTFS", Liberi = 3060000000000L, Totale = 6047313952768L, UsatoPct = 49 },
                new DiskInfo { Nome = "F:\\", Etichetta = "Foto SSD", Tipo = "USB", Formato = "NTFS", Liberi = 101000000000L, Totale = 536870912000L, UsatoPct = 81 }
            };
            RenderDiskCards();
            _cfg.Favorites.Clear();
            _cfg.Favorites.Add(new FavoriteEntry { Label = "Backup USB", Path = @"E:\Backup_USB" });
            _cfg.Favorites.Add(new FavoriteEntry { Label = "NAS Archivio", Path = @"V:\NAS_Archivio" });
            _cfg.Favorites.Add(new FavoriteEntry { Label = "Archivio Foto", Path = @"F:\Archivio_Foto" });
            RenderFavorites();
            _txtSource.Text = @"D:\Video\Vacanze_2026";
            _txtSourceSummary.Text = "1 cartella";
            _txtDest.Text = @"E:\Backup_USB\Vacanze_2026";
            _txtDestSpace.Text = "Liberi: 1,42 TB";
            _txtDestSpace.Foreground = UiTheme.Brush("#4ADE80");
            _extraDests.Clear();
            _extraDests.Add(@"V:\NAS_Archivio\Vacanze_2026");
            RenderExtraDests();

            UpdateFilterCounts();
            UpdateSelectedJobView();
        }

        public void SelectMainTabForScreenshot(string tab)
        {
            if (tab == "NEW") _tabNewJob.IsChecked = true;
            else if (tab == "VERIFY") _tabVerify.IsChecked = true;
            else _tabTransfers.IsChecked = true;
        }
    }
}
