using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml;
using Forms = System.Windows.Forms;

namespace LSApple
{
    class FileVm : VmBase
    {
        // 必须是属性，字段无法被 WPF 绑定，列表行会是空白
        public string Name { get; set; }
        public string Meta { get; set; }
        public string Glyph { get; set; }
        public string Path { get; set; }
        public long Size { get; set; }
    }

    class DeviceVm : VmBase
    {
        public Peer Peer;
        bool _sel;

        public string Alias { get { return Peer.Alias; } }
        public string Glyph { get { return Peer.Glyph; } }

        public string Meta
        {
            get
            {
                bool online = (DateTime.Now - Peer.Seen).TotalSeconds < 40;
                return Peer.TypeName + " · " + Peer.Ip + (online ? "" : " · 离线");
            }
        }

        public bool IsSelected
        {
            get { return _sel; }
            set { if (_sel != value) { _sel = value; Raise("IsSelected"); } }
        }

        bool _dropTarget;

        public bool IsDropTarget
        {
            get { return _dropTarget; }
            set { if (_dropTarget != value) { _dropTarget = value; Raise("IsDropTarget"); } }
        }

        public Visibility FavoriteVisibility
        {
            get { return Program.IsFavoriteStatic(this.Peer.Key) ? Visibility.Visible : Visibility.Collapsed; }
        }

        public double CardWidth = 248;

        public void Refresh()
        {
            Raise("Alias");
            Raise("Meta");
            Raise("Glyph");
            Raise("FavoriteVisibility");
            Raise("CardWidth");
        }
    }

    class HistoryVm
    {
        // 必须是属性，字段不会被 WPF 绑定到
        public string Name { get; set; }
        public string Meta { get; set; }
        public string Time { get; set; }
        public string Glyph { get; set; }

        public HistoryVm()
        {
            Name = "";
            Meta = "";
            Time = "";
            Glyph = "\uE898";
        }
    }

    class Controller
    {
        readonly Window _win;
        AppCore _core;
        Settings S;
        Forms.NotifyIcon _tray;
        System.Drawing.Icon _trayIcon;   // 托盘图标要留引用，否则被回收后通知区变黑块
        System.Media.SoundPlayer _snd;
        DispatcherTimer _toastTimer;
        DispatcherTimer _tickTimer;

        Grid _overlay;
        TextBlock _ovTitle;
        TextBlock _ovHint;
        TextBox _ovInput;
        Button _ovOk;
        Action<string> _ovCallback;
        Action _ovCancel;
        bool _ovMulti;

        readonly ObservableCollection<FileVm> _files = new ObservableCollection<FileVm>();
        readonly ObservableCollection<DeviceVm> _devices = new ObservableCollection<DeviceVm>();
        readonly ObservableCollection<OutTransfer> _outgoing = new ObservableCollection<OutTransfer>();
        readonly ObservableCollection<InSession> _incomingActive = new ObservableCollection<InSession>();
        readonly ObservableCollection<HistoryVm> _history = new ObservableCollection<HistoryVm>();
        readonly HashSet<string> _selected = new HashSet<string>();
        InSession _pending;
        bool _suspend;
        readonly List<string> _autoPaths = new List<string>();
        string _autoTo;
        int _startPage;
        string _dndTestPath;
        bool _quitting;

        // 控件
        Grid _titleBar; FrameworkElement _logo; Button _btnMin, _btnClose;
        RadioButton _navSend, _navReceive, _navHistory, _navSettings;
        TextBlock _meAlias, _meAddr;
        Grid _pageSend, _pageReceive, _pageHistory, _pageSettings;
        TextBlock _sendSub, _sendSummary, _cardSendHint; Button _btnSend, _btnPasteClip;
        Border _dropCard;
        Border _filesCard; TextBlock _filesTitle; Button _btnClearFiles; ItemsControl _fileList;
        TextBlock _scanHint; Button _btnManual; Border _deviceEmpty; ItemsControl _deviceList;
        Border _sendProgressCard; ItemsControl _sendProgressList;
        Border _sendIncomingHint; TextBlock _sendIncomingText; Button _btnGoReceive;
        EllipseHelper _dot;
        TextBlock _serverState, _serverAddr, _recvDest; Button _btnOpenDest, _btnChangeDest;
        ToggleButton _swQuickSave, _swQuickSave2, _swCopyText, _swEncryption, _swRequirePin, _swTray;
        ToggleButton _swAutoStart, _swSilent, _swSendTo, _swCardSend, _swUpdate;
        ToggleButton _swVerifySum, _swCreateSum;
        Button _btnTop;
        Border _incomingCard; TextBlock _incomingTitle, _incomingFrom; ItemsControl _incomingFileList;
        Button _btnDecline, _btnAccept;
        Border _recvProgressCard; ItemsControl _recvProgressList; Border _recvTipCard;
        Button _btnClearHistory; Border _historyEmpty; ItemsControl _historyList;
        TextBox _txtAlias, _txtPort, _txtDest, _txtPin; Button _btnBrowseDest2; Grid _pinRow;
        TextBlock _netInfo; Button _btnRestart; TextBlock _versionText;
        // 设置页最下方显示的软件版本号；发版时改这一处
        public const string AppVersion = "1.0.7";
        Border _toast; TextBlock _toastText;
        Border _rootBorder;
        ColumnDefinition _sideCol; Grid _sideHead; Button _btnCollapse; System.Windows.Shapes.Path _chev;
        TextBlock _navHeader; Border _meCard;
        RadioButton[] _navItems; StackPanel[] _navRows; Viewbox[] _navIcons; TextBlock[] _navLabels;
        bool _sideCollapsed;
        bool _autoSidebar;
        Grid _rowAlias, _rowPort, _rowDest; FrameworkElement _destStack; bool _rowsNarrow;

        // 供 Program.Main 判断是否静默启动（启动时不弹窗口）
        public bool SilentStart { get { return S != null && S.SilentStart; } }

        public Controller(Window win, string[] args)
        {
            _win = win;
            Resolve();
            Program.Current = this;
            S = Settings.Load();
            ApplyArgs(args);
            // 资源管理器「发送到」/ 把文件拖到 exe 上时，命令行里是裸路径（没有开关）
            foreach (string p in Program.ArgPaths(args))
            {
                if (!_autoPaths.Contains(p)) _autoPaths.Add(p);
            }
            Program.SettingsRef = S;
            _core = new AppCore();
            _core.S = S;

            WireChrome();
            WireNav();
            WireSendPage();
            WireReceivePage();
            WireSettingsPage();
            WireHistoryPage();
            ApplySettingsToUi();
            SetSidebar(S.SidebarCollapsed, false);
            HookCore();
            SetupTray();
            StartSingleInstanceListener();
            _core.Start();
            RefreshDevices();
            FillHistory();
            RefreshState();
            RefreshMe();
            ShowPage(_startPage);

            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromSeconds(4);
            _tickTimer.Tick += delegate { RefreshDevices(); RefreshState(); };
            _tickTimer.Start();

            if (_autoPaths.Count > 0)
            {
                List<string> pending = new List<string>(_autoPaths);
                _autoPaths.Clear();
                AddPaths(pending.ToArray());
            }
            if (!string.IsNullOrEmpty(_autoTo)) StartAutoSend();
            if (!string.IsNullOrEmpty(_dndTestPath)) StartDndTest();
            EnsureNameMigration();   // 改名后第一次启动：清掉旧名字的「发送到」快捷方式与自启动项
            EnsureSendTo();   // 便携目录换了的话，把「发送到」里的快捷方式指回当前 exe
            if (S.AutoCheckUpdate) StartUpdateCheck();
        }

        // ------------------------------------------------ 自动检查更新
        // 启动几秒后悄悄问一下 GitHub 有没有新版本；有就弹窗列出更新内容，让用户自己决定
        void StartUpdateCheck()
        {
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromSeconds(6);
            t.Tick += delegate { t.Stop(); CheckUpdates(true); };
            t.Start();
        }

        void CheckUpdates(bool auto)
        {
            Thread th = new Thread(delegate ()
            {
                UpdateInfo info = null;
                string err = "";
                try { info = Updater.Check(); }
                catch (Exception ex) { err = ex.Message; }
                _win.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (info == null)
                    {
                        if (!auto) Toast("检查更新失败，稍后再试");
                        Debug.WriteLine("update check failed: " + err);
                        return;
                    }
                    if (Updater.Compare(info.Version, AppVersion) <= 0)
                    {
                        if (!auto) Toast("已经是最新版本 " + AppVersion);
                        return;
                    }
                    // 用户点过「不再提醒」的版本，自动检查时不再弹
                    if (auto && !string.IsNullOrEmpty(S.SkipVersion) && Updater.Compare(info.Version, S.SkipVersion) <= 0) return;
                    ShowUpdate(info);
                }));
            });
            th.IsBackground = true;
            th.Start();
        }

        void ShowUpdate(UpdateInfo info)
        {
            if (Updater.Busy) return;
            try
            {
                UpdateWindow w = new UpdateWindow(_win, S, info, Toast);
                w.Show();
                w.Activate();
            }
            catch { }
        }

        // 测试用：--dndtest <文件> 等设备出现后模拟"拖到设备卡上直接发送"
        void StartDndTest()
        {
            string p = _dndTestPath;
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromSeconds(6);
            t.Tick += delegate
            {
                t.Stop();
                if (_devices.Count == 0) { Toast("dndtest: 未发现设备"); return; }
                SendDirect(_devices[0], new string[] { p });
            };
            t.Start();
        }

        // 测试用：--send 预置文件，--auto 自动发送到指定别名的设备
        void StartAutoSend()
        {
            string target = _autoTo;
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromSeconds(1.5);
            t.Tick += delegate
            {
                foreach (DeviceVm vm in _devices)
                {
                    if (vm.Peer.Alias != null && vm.Peer.Alias.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _selected.Clear();
                        _selected.Add(vm.Peer.Key);
                        vm.IsSelected = true;
                        t.Stop();
                        DoSend();
                        return;
                    }
                }
            };
            t.Start();
        }

        T El<T>(string name) where T : class { return _win.FindName(name) as T; }

        void Resolve()
        {
            _titleBar = El<Grid>("TitleBar");
            _logo = El<FrameworkElement>("Logo");
            _btnMin = El<Button>("BtnMin");
            _btnClose = El<Button>("BtnClose");
            _navSend = El<RadioButton>("NavSend");
            _navReceive = El<RadioButton>("NavReceive");
            _navHistory = El<RadioButton>("NavHistory");
            _navSettings = El<RadioButton>("NavSettings");
            _sideCol = El<ColumnDefinition>("SidebarCol");
            _sideHead = El<Grid>("SideHead");
            _btnCollapse = El<Button>("BtnCollapse");
            _chev = El<System.Windows.Shapes.Path>("Chev");
            _navHeader = El<TextBlock>("NavHeader");
            _meCard = El<Border>("MeCard");
            _navItems = new RadioButton[] { _navSend, _navReceive, _navHistory, _navSettings };
            _navRows = new StackPanel[] { El<StackPanel>("RowSend"), El<StackPanel>("RowReceive"), El<StackPanel>("RowHistory"), El<StackPanel>("RowSettings") };
            _navIcons = new Viewbox[] { El<Viewbox>("IcSend"), El<Viewbox>("IcReceive"), El<Viewbox>("IcHistory"), El<Viewbox>("IcSettings") };
            _navLabels = new TextBlock[] { El<TextBlock>("LblSend"), El<TextBlock>("LblReceive"), El<TextBlock>("LblHistory"), El<TextBlock>("LblSettings") };
            _meAlias = El<TextBlock>("MeAlias");
            _meAddr = El<TextBlock>("MeAddr");
            _pageSend = El<Grid>("PageSend");
            _pageReceive = El<Grid>("PageReceive");
            _pageHistory = El<Grid>("PageHistory");
            _pageSettings = El<Grid>("PageSettings");
            _sendSub = El<TextBlock>("SendSub");
            _sendSummary = El<TextBlock>("SendSummary");
            _cardSendHint = El<TextBlock>("CardSendHint");
            _btnSend = El<Button>("BtnSend");
            _btnPasteClip = El<Button>("BtnPasteClip");
            _dropCard = El<Border>("DropCard");
            _filesCard = El<Border>("FilesCard");
            _filesTitle = El<TextBlock>("FilesTitle");
            _btnClearFiles = El<Button>("BtnClearFiles");
            _fileList = El<ItemsControl>("FileList");
            _scanHint = El<TextBlock>("ScanHint");
            _btnManual = El<Button>("BtnManual");
            _deviceEmpty = El<Border>("DeviceEmpty");
            _deviceList = El<ItemsControl>("DeviceList");
            _sendProgressCard = El<Border>("SendProgressCard");
            _sendProgressList = El<ItemsControl>("SendProgressList");
            _sendIncomingHint = El<Border>("SendIncomingHint");
            _sendIncomingText = El<TextBlock>("SendIncomingText");
            _btnGoReceive = El<Button>("BtnGoReceive");
            _serverState = El<TextBlock>("ServerState");
            _serverAddr = El<TextBlock>("ServerAddr");
            _recvDest = El<TextBlock>("RecvDest");
            _btnOpenDest = El<Button>("BtnOpenDest");
            _btnChangeDest = El<Button>("BtnChangeDest");
            _swQuickSave = El<ToggleButton>("SwQuickSave");
            _swQuickSave2 = El<ToggleButton>("SwQuickSave2");
            _swCopyText = El<ToggleButton>("SwCopyText");
            _swEncryption = El<ToggleButton>("SwEncryption");
            _swRequirePin = El<ToggleButton>("SwRequirePin");
            _swTray = El<ToggleButton>("SwTray");
            _swAutoStart = El<ToggleButton>("SwAutoStart");
            _swSilent = El<ToggleButton>("SwSilent");
            _swSendTo = El<ToggleButton>("SwSendTo");
            _swCardSend = El<ToggleButton>("SwCardSend");
            _swUpdate = El<ToggleButton>("SwUpdate");
            _swVerifySum = El<ToggleButton>("SwVerifySum");
            _swCreateSum = El<ToggleButton>("SwCreateSum");
            _btnTop = El<Button>("BtnTop");
            _incomingCard = El<Border>("IncomingCard");
            _incomingTitle = El<TextBlock>("IncomingTitle");
            _incomingFrom = El<TextBlock>("IncomingFrom");
            _incomingFileList = El<ItemsControl>("IncomingFileList");
            _btnDecline = El<Button>("BtnDecline");
            _btnAccept = El<Button>("BtnAccept");
            _recvProgressCard = El<Border>("RecvProgressCard");
            _recvProgressList = El<ItemsControl>("RecvProgressList");
            _recvTipCard = El<Border>("RecvTipCard");
            _btnClearHistory = El<Button>("BtnClearHistory");
            _historyEmpty = El<Border>("HistoryEmpty");
            _historyList = El<ItemsControl>("HistoryList");
            _txtAlias = El<TextBox>("TxtAlias");
            _txtPort = El<TextBox>("TxtPort");
            _txtDest = El<TextBox>("TxtDest");
            _txtPin = El<TextBox>("TxtPin");
            _pinRow = El<Grid>("PinRow");
            _rowAlias = El<Grid>("RowAlias");
            _rowPort = El<Grid>("RowPort");
            _rowDest = El<Grid>("RowDest");
            _destStack = El<FrameworkElement>("DestStack");
            _btnBrowseDest2 = El<Button>("BtnBrowseDest2");
            _netInfo = El<TextBlock>("NetInfo");
            _btnRestart = El<Button>("BtnRestart");
            _versionText = El<TextBlock>("VersionText");
            _toast = El<Border>("Toast");
            _toastText = El<TextBlock>("ToastText");
            _dot = new EllipseHelper(El<System.Windows.Shapes.Ellipse>("ServerDot"));
            _toastTimer = new DispatcherTimer();
            _toastTimer.Interval = TimeSpan.FromSeconds(2.8);
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                _toast.Visibility = Visibility.Collapsed;
            };
        }

        class EllipseHelper
        {
            readonly System.Windows.Shapes.Ellipse _e;
            public EllipseHelper(System.Windows.Shapes.Ellipse e) { _e = e; }
            public void Set(Color c)
            {
                if (_e == null) return;
                SolidColorBrush b = new SolidColorBrush(c);
                b.Freeze();
                _e.Fill = b;
            }
        }

        // ------------------------------------------------ 窗口
        void WireChrome()
        {
            _btnClose.Click += delegate { HideToTray(); };
            if (_btnCollapse != null)
            {
                _btnCollapse.Click += delegate { SetSidebar(!_sideCollapsed, true); };
            }
            _btnMin.Click += delegate
            {
                if (S.MinimizeToTray && _tray != null)
                {
                    _win.Hide();
                    _tray.Visible = true;
                    // 缩到托盘同样静默：不弹通知气泡，也不响提示音
                }
                else _win.WindowState = WindowState.Minimized;
            };
            _titleBar.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { _win.DragMove(); } catch { }
                }
            };
            _win.SourceInitialized += delegate { ApplyDwm(); RemoveMaximizeBox(); HookMaximizeBounds(); };
            _win.SizeChanged += delegate { AutoSidebar(); };
            _win.StateChanged += delegate
            {
                if (_win.WindowState == WindowState.Maximized) _win.WindowState = WindowState.Normal;
            };
            _win.Loaded += delegate
            {
                LoadLogo();
                if (S.W > 300 && S.H > 300)
                {
                    _win.Width = S.W;
                    _win.Height = S.H;
                }
                if (S.X > -1000 && S.Y > -1000 && S.X != -1)
                {
                    try { _win.Left = S.X; _win.Top = S.Y; } catch { }
                }
                else
                {
                    _win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                }
                try
                {
                    byte[] ico = AppCore.GetResource("app.ico");
                    if (ico != null)
                    {
                        using (MemoryStream ms = new MemoryStream(ico))
                        {
                            System.Drawing.Icon icon = new System.Drawing.Icon(ms, new System.Drawing.Size(32, 32));
                            // 源矩形必须取整张图标：之前误写成 1x1 只拿了左上角透明像素，任务栏按钮就渲染成黑块
                            _win.Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, new Int32Rect(0, 0, icon.Width, icon.Height), BitmapSizeOptions.FromEmptyOptions());
                        }
                    }
                }
                catch { }
            };
            _win.Closing += delegate(object s, CancelEventArgs e)
            {
                if (!_quitting)
                {
                    e.Cancel = true;
                    HideToTray();
                    return;
                }
                SaveWindowState();
                _core.Stop();
                if (_tray != null) _tray.Visible = false;
            };
            _win.Closed += delegate { Application.Current.Shutdown(); };

            _win.DragEnter += DragOverHandler;
            _win.DragOver += DragOverHandler;
            _win.DragLeave += delegate { SetDropHighlight(false); ClearDropTargets(); };
            _win.Drop += DropHandler;
        }

        // 拖进来的纯文本（从别的程序里拖一段选中文字过来）
        static string GetDraggedText(IDataObject data)
        {
            if (data == null) return null;
            string[] formats = new string[] { DataFormats.UnicodeText, DataFormats.Text, "Text" };
            foreach (string f in formats)
            {
                try
                {
                    if (!data.GetDataPresent(f)) continue;
                    string s = data.GetData(f) as string;
                    if (!string.IsNullOrEmpty(s) && s.Trim().Length > 0) return s;
                }
                catch { }
            }
            return null;
        }

        void DragOverHandler(object sender, DragEventArgs e)
        {
            ClearDropTargets();
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || GetDraggedText(e.Data) != null)
            {
                e.Effects = DragDropEffects.Copy;
                SetDropHighlight(true);
            }
            else e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        void DropHandler(object sender, DragEventArgs e)
        {
            SetDropHighlight(false);
            ClearDropTargets();
            string[] arr = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (arr != null && arr.Length > 0)
            {
                AddPaths(arr);
                return;
            }
            string text = GetDraggedText(e.Data);
            if (text == null) return;
            string path = TextToFile(text);
            if (path == null) return;
            AddPaths(new string[] { path });
            Toast("拖入的文本已加入待发送");
        }

        void SetDropHighlight(bool on)
        {
            if (_dropCard == null) return;
            _dropCard.Background = new SolidColorBrush(on ? Color.FromRgb(0xF1, 0xF9, 0xF2) : Color.FromRgb(0xFA, 0xFA, 0xFB));
            _dropCard.BorderBrush = new SolidColorBrush(on ? Color.FromRgb(0x1E, 0x8E, 0x3E) : Color.FromRgb(0xE4, 0xE4, 0xE9));
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        void ApplyDwm()
        {
            IntPtr hwnd = new WindowInteropHelper(_win).Handle;
            bool rounded = false;
            try
            {
                int corner = 2; // DWMWCP_ROUND
                rounded = DwmSetWindowAttribute(hwnd, 33, ref corner, 4) == 0;
            }
            catch { }
            try
            {
                // COLORREF 0x00BBGGRR -> #E2E2E7
                int color = unchecked((int)0x00E7E2E2);
                DwmSetWindowAttribute(hwnd, 34, ref color, 4);
            }
            catch { }

            // 1 像素边框：系统 DWM 边框不可用时用 WPF 兜底
            _rootBorder = new Border();
            _rootBorder.BorderThickness = new Thickness(1);
            _rootBorder.BorderBrush = rounded ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(0xE2, 0xE2, 0xE7));
            _rootBorder.IsHitTestVisible = false;
            Grid root = El<Grid>("RootGrid");
            if (root != null)
            {
                Grid.SetRowSpan(_rootBorder, 2);
                root.Children.Add(_rootBorder);
            }
        }

        void RemoveMaximizeBox()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(_win).Handle;
                int style = GetWindowLong(hwnd, -16); // GWL_STYLE
                style &= ~0x00010000; // WS_MAXIMIZEBOX
                SetWindowLong(hwnd, -16, style);
                // 改完样式必须让 DWM 重算非客户区，否则任务栏缩略图/预览会画成黑块
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                    0x0020 | 0x0001 | 0x0002 | 0x0004); // SWP_FRAMECHANGED|NOSIZE|NOMOVE|NOZORDER
            }
            catch { }
        }

        // ------------------------------------------------ 最大化时别盖住任务栏
        // WindowStyle=None + WindowChrome 的窗口最大化时会铺满整个屏幕，
        // 把 Win11 任务栏整条盖住（视觉上像任务栏黑掉/消失）。
        // 这里接管 WM_GETMINMAXINFO，把最大化尺寸限制到当前显示器的工作区。
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, int flags);

        [StructLayout(LayoutKind.Sequential)]
        struct POINTAPI { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        struct RECTAPI { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MINMAXINFO
        {
            public POINTAPI ptReserved;
            public POINTAPI ptMaxSize;
            public POINTAPI ptMaxPosition;
            public POINTAPI ptMinTrackSize;
            public POINTAPI ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECTAPI rcMonitor;
            public RECTAPI rcWork;
            public int dwFlags;
        }

        const int WM_GETMINMAXINFO = 0x0024;

        void HookMaximizeBounds()
        {
            try
            {
                HwndSource src = PresentationSource.FromVisual(_win) as HwndSource;
                if (src != null) src.AddHook(MaximizeBoundsProc);
            }
            catch { }
        }

        IntPtr MaximizeBoundsProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_GETMINMAXINFO) return IntPtr.Zero;
            try
            {
                IntPtr mon = MonitorFromWindow(hwnd, 2); // MONITOR_DEFAULTTONEAREST
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(mon, ref mi)) return IntPtr.Zero;

                MINMAXINFO mmi = (MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
                // 最大化位置/尺寸都相对显示器左上角
                mmi.ptMaxPosition.x = mi.rcWork.left - mi.rcMonitor.left;
                mmi.ptMaxPosition.y = mi.rcWork.top - mi.rcMonitor.top;
                mmi.ptMaxSize.x = mi.rcWork.right - mi.rcWork.left;
                mmi.ptMaxSize.y = mi.rcWork.bottom - mi.rcWork.top;
                Marshal.StructureToPtr(mmi, lParam, true);
                handled = true;
            }
            catch { }
            return IntPtr.Zero;
        }

        void LoadLogo()
        {
            // 标题栏 logo：从嵌入资源加载「纯青色圆盘」位图
            try
            {
                byte[] png = AppCore.GetResource("logo.png");
                if (png == null) return;
                System.Windows.Controls.Image img = _logo as System.Windows.Controls.Image;
                if (img == null) return;
                BitmapImage bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = new MemoryStream(png);
                bmp.EndInit();
                img.Source = bmp;
            }
            catch { }
        }

        void SaveWindowState()
        {
            try
            {
                if (_win.WindowState == WindowState.Normal)
                {
                    S.W = _win.Width;
                    S.H = _win.Height;
                    S.X = _win.Left;
                    S.Y = _win.Top;
                }
                S.Save();
            }
            catch { }
        }

        // ------------------------------------------------ 导航
        void WireNav()
        {
            _navSend.Click += delegate { ShowPage(0); };
            _navReceive.Click += delegate { ShowPage(1); };
            _navHistory.Click += delegate { ShowPage(2); };
            _navSettings.Click += delegate { ShowPage(3); };
        }

        void ShowPage(int i)
        {
            _pageSend.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            _pageReceive.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
            _pageHistory.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
            _pageSettings.Visibility = i == 3 ? Visibility.Visible : Visibility.Collapsed;
            _navSend.IsChecked = i == 0;
            _navReceive.IsChecked = i == 1;
            _navHistory.IsChecked = i == 2;
            _navSettings.IsChecked = i == 3;
        }

        // ------------------------------------------------ 发送页
        void WireSendPage()
        {
            _fileList.ItemsSource = _files;
            _deviceList.ItemsSource = _devices;
            _sendProgressList.ItemsSource = _outgoing;
            _recvProgressList.ItemsSource = _incomingActive;

            _btnClearFiles.Click += delegate { _files.Clear(); RefreshState(); };
            _fileList.AddHandler(Button.ClickEvent, new RoutedEventHandler(FileRowClick), true);
            _deviceList.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(DeviceClick), true);
            _deviceList.AddHandler(UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler(DeviceRightClick), true);
            _deviceList.AddHandler(UIElement.DragOverEvent, new DragEventHandler(DeviceDragOver), true);
            _deviceList.AddHandler(UIElement.DropEvent, new DragEventHandler(DeviceDrop), true);
            _btnSend.Click += delegate { PickOrSend(); };
            _btnPasteClip.Click += delegate { PasteClipboardAndSend(); };
            _btnGoReceive.Click += delegate { ShowPage(1); };
            _btnManual.Click += delegate { PromptManualIp(); };
            SetupSendContextMenu();
        }

        // 拖放框右键菜单：选择文件 / 剪贴板有文本时「粘贴剪切板并发送」
        void SetupSendContextMenu()
        {
            ContextMenu cm = new ContextMenu();
            MenuItem pick = new MenuItem { Header = "选择文件…" };
            pick.Click += delegate { PickFiles(); };
            MenuItem paste = new MenuItem { Header = "粘贴剪切板并发送" };
            paste.Click += delegate { PasteClipboardAndSend(); };
            cm.Items.Add(pick);
            cm.Items.Add(new Separator());
            cm.Items.Add(paste);
            cm.Opened += delegate
            {
                bool has = HasClipboardContent();
                paste.IsEnabled = has;
                paste.Header = has ? "粘贴剪切板并发送" : "粘贴剪切板并发送（剪贴板为空）";
            };
            _dropCard.ContextMenu = cm;
            _dropCard.MouseRightButtonUp += delegate { cm.IsOpen = true; };
        }

        // 剪贴板里有文本 / 图片（截图）/ 文件都能发
        static bool HasClipboardContent()
        {
            try
            {
                if (System.Windows.Clipboard.ContainsImage()) return true;
                if (System.Windows.Clipboard.ContainsFileDropList() && System.Windows.Clipboard.GetFileDropList().Count > 0) return true;
                return System.Windows.Clipboard.ContainsText() && !string.IsNullOrEmpty(System.Windows.Clipboard.GetText().Trim());
            }
            catch { return false; }
        }

        // 剪贴板文本另存成 txt 再走普通发送流程（对方收到一个 txt 文件）
        string TextToFile(string text)
        {
            string name = text.Trim();
            if (name.Length > 24) name = name.Substring(0, 24);
            name = Util.SafeName(name.Replace("\r", " ").Replace("\n", " ")) + ".txt";
            string dir = System.IO.Path.Combine(Paths.DataDir, "text");
            try { Directory.CreateDirectory(dir); } catch { }
            string path = System.IO.Path.Combine(dir, name);
            try
            {
                File.WriteAllText(path, text, new UTF8Encoding(true));
            }
            catch (Exception ex) { Toast("保存失败：" + ex.Message); return null; }
            return path;
        }

        // 截图（剪贴板里的图片）存成 PNG，走普通发送流程
        string ImageToFile(BitmapSource img)
        {
            string dir = System.IO.Path.Combine(Paths.DataDir, "clip");
            try { Directory.CreateDirectory(dir); } catch { }
            string name = "截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".png";
            string path = System.IO.Path.Combine(dir, name);
            try
            {
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(img));
                using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                {
                    enc.Save(fs);
                }
            }
            catch (Exception ex) { Toast("保存图片失败：" + ex.Message); return null; }
            return path;
        }

        // 按钮 + 右键菜单共用：剪贴板里的图片 → txt 文本 → 文件，都走同一条发送流程
        void PasteClipboardAndSend()
        {
            List<string> paths = new List<string>();
            string kind = "";
            try
            {
                if (System.Windows.Clipboard.ContainsImage())
                {
                    BitmapSource img = System.Windows.Clipboard.GetImage();
                    if (img != null)
                    {
                        string ip = ImageToFile(img);
                        if (ip != null) { paths.Add(ip); kind = "截图"; }
                    }
                }
                if (paths.Count == 0 && System.Windows.Clipboard.ContainsFileDropList())
                {
                    foreach (string f in System.Windows.Clipboard.GetFileDropList())
                    {
                        if (!string.IsNullOrEmpty(f)) paths.Add(f);
                    }
                    if (paths.Count > 0) kind = "文件";
                }
                if (paths.Count == 0 && System.Windows.Clipboard.ContainsText())
                {
                    string text = System.Windows.Clipboard.GetText();
                    if (!string.IsNullOrEmpty(text) && text.Trim().Length > 0)
                    {
                        string tp = TextToFile(text);
                        if (tp != null) { paths.Add(tp); kind = "文本"; }
                    }
                }
            }
            catch (Exception ex)
            {
                Toast("读取剪贴板失败：" + ex.Message);
                return;
            }

            if (paths.Count == 0)
            {
                Toast("剪贴板里没有可发送的内容");
                return;
            }
            AddPaths(paths.ToArray());
            if (_selected.Count > 0)
            {
                DoSend();
                return;
            }
            Toast("剪贴板" + kind + "已加入待发送，点选设备后按发送");
        }

        void FileRowClick(object sender, RoutedEventArgs e)
        {
            Button b = e.OriginalSource as Button;
            if (b == null) return;
            FileVm vm = b.Tag as FileVm;
            if (vm == null) return;
            e.Handled = true;
            _files.Remove(vm);
            RefreshState();
        }

        void DeviceClick(object sender, MouseButtonEventArgs e)
        {
            DeviceVm vm = FindDeviceVm(e.OriginalSource);
            if (vm == null) return;
            ToggleDevice(vm);
            e.Handled = true;
        }

        void DeviceRightClick(object sender, MouseButtonEventArgs e)
        {
            DeviceVm vm = FindDeviceVm(e.OriginalSource);
            if (vm == null) return;
            _core.ToggleFavorite(vm.Peer.Key);
            vm.Refresh();
            Toast(_core.IsFavorite(vm.Peer.Key) ? "已收藏 " + vm.Alias : "已取消收藏");
            e.Handled = true;
        }

        void DeviceDragOver(object sender, DragEventArgs e)
        {
            DeviceVm vm = DeviceAt(e);
            if (vm == null || (!e.Data.GetDataPresent(DataFormats.FileDrop) && GetDraggedText(e.Data) == null))
            {
                ClearDropTargets();
                return;
            }
            SetDropHighlight(false);
            SetDropTarget(vm);
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }

        void DeviceDrop(object sender, DragEventArgs e)
        {
            DeviceVm vm = DeviceAt(e);
            if (vm == null) return;
            string[] arr = e.Data.GetData(DataFormats.FileDrop) as string[];
            string text = (arr == null || arr.Length == 0) ? GetDraggedText(e.Data) : null;
            e.Handled = true;
            ClearDropTargets();
            SetDropHighlight(false);
            if (arr != null && arr.Length > 0)
            {
                SendDirect(vm, arr);
                return;
            }
            if (text != null) SendTextDirect(vm, text);
        }

        // 拖到设备卡上的纯文本：直接发给这台设备，不进入待发送列表
        void SendTextDirect(DeviceVm vm, string text)
        {
            string path = TextToFile(text);
            if (path == null) return;
            List<SendItem> items = ExpandPaths(new string[] { path });
            if (items.Count == 0) return;
            _core.SendTo(new List<Peer> { vm.Peer }, items);
            Toast("已把拖入的文本发送给 " + vm.Peer.Alias);
        }

        // 拖放事件里用命中测试拿光标下的控件，再往上找设备卡，比 OriginalSource 可靠
        DeviceVm DeviceAt(DragEventArgs e)
        {
            HitTestResult hr = VisualTreeHelper.HitTest(_deviceList, e.GetPosition(_deviceList));
            if (hr == null) return null;
            return FindDeviceVm(hr.VisualHit);
        }

        void SetDropTarget(DeviceVm target)
        {
            foreach (DeviceVm vm in _devices) vm.IsDropTarget = (vm == target && target != null);
        }

        void ClearDropTargets()
        {
            foreach (DeviceVm vm in _devices) vm.IsDropTarget = false;
        }

        // 直接把拖到设备卡上的文件发出去，不进入待发送列表
        void SendDirect(DeviceVm vm, string[] paths)
        {
            List<SendItem> items = ExpandPaths(paths);
            if (items.Count == 0)
            {
                Toast("没有可发送的文件");
                return;
            }
            if (!_selected.Contains(vm.Peer.Key))
            {
                _selected.Add(vm.Peer.Key);
                vm.IsSelected = true;
            }
            RefreshState();
            _core.SendTo(new List<Peer> { vm.Peer }, items);
            Toast("发送 " + items.Count + " 个文件到 " + vm.Alias);
        }

        DeviceVm FindDeviceVm(object src)
        {
            DependencyObject d = src as DependencyObject;
            while (d != null)
            {
                FrameworkElement fe = d as FrameworkElement;
                if (fe != null)
                {
                    DeviceVm vm = fe.DataContext as DeviceVm;
                    if (vm != null) return vm;
                }
                d = VisualTreeHelper.GetParent(d);
            }
            return null;
        }

        void ToggleDevice(DeviceVm vm)
        {
            bool wasSelected = _selected.Contains(vm.Peer.Key);
            if (wasSelected) _selected.Remove(vm.Peer.Key);
            else _selected.Add(vm.Peer.Key);
            vm.IsSelected = _selected.Contains(vm.Peer.Key);
            RefreshState();
            // 待发送里已经有文件时，点设备卡片就等于"发给它"，不用再点上面的发送按钮
            // 用户在发送页把「点卡片直接发」关掉后，点卡片只算选中，还要再点一次「发送」确认
            if (!wasSelected && _files.Count > 0)
            {
                if (S.SendOnCardClick) DoSend();
                else Toast("已选中 " + vm.Alias + "，点「发送」开始");
            }
        }

        public void AddPaths(string[] paths)
        {
            List<SendItem> items = ExpandPaths(paths);
            foreach (SendItem it in items)
            {
                FileVm vm = new FileVm();
                vm.Name = it.Name;
                vm.Path = it.Path;
                vm.Size = it.Size;
                vm.Meta = Util.Human(it.Size);
                vm.Glyph = Util.GlyphFor(it.Path, false);
                _files.Add(vm);
            }
            if (items.Count > 0)
            {
                ShowPage(0);
                RefreshState();
            }
        }

        public static List<SendItem> ExpandPaths(IEnumerable<string> paths)
        {
            List<SendItem> list = new List<SendItem>();
            foreach (string p in paths)
            {
                try
                {
                    if (Directory.Exists(p))
                    {
                        string root = p.TrimEnd('\\', '/');
                        string parent = System.IO.Path.GetDirectoryName(root);
                        string[] all = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                        foreach (string f in all)
                        {
                            SendItem it = new SendItem();
                            it.Path = f;
                            it.Name = f.Substring(parent.Length + 1).Replace('\\', '/');
                            it.Size = new FileInfo(f).Length;
                            it.Mime = Util.MimeOf(f);
                            list.Add(it);
                        }
                    }
                    else if (File.Exists(p))
                    {
                        SendItem it = new SendItem();
                        it.Path = p;
                        it.Name = System.IO.Path.GetFileName(p);
                        it.Size = new FileInfo(p).Length;
                        it.Mime = Util.MimeOf(p);
                        list.Add(it);
                    }
                }
                catch { }
            }
            return list;
        }

        void RefreshState()
        {
            long total = 0;
            foreach (FileVm f in _files) total += f.Size;
            _filesCard.Visibility = _files.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _filesTitle.Text = "待发送 (" + _files.Count.ToString(CultureInfo.InvariantCulture) + ")";
            _sendProgressCard.Visibility = _outgoing.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _recvProgressCard.Visibility = _incomingActive.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            int nSel = _selected.Count;
            if (_files.Count == 0)
            {
                _sendSummary.Text = "";
                _btnSend.IsEnabled = true;
            }
            else
            {
                _sendSummary.Text = _files.Count + " 个文件 · " + Util.Human(total) + (nSel > 0 ? " · 已选 " + nSel + " 台设备" + (S.SendOnCardClick ? "" : "，点「发送」开始") : (S.SendOnCardClick ? " · 点下方设备卡片直接发" : " · 点下方卡片选设备"));
                _btnSend.IsEnabled = true;
            }
            _deviceEmpty.Visibility = _devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _scanHint.Text = _devices.Count == 0 ? "正在搜索…" : "自动刷新";
            _scanHint.Foreground = new SolidColorBrush(Color.FromRgb(0xA1, 0xA1, 0xA6));
        }

        // 一个按钮走完：没内容时打开选择框，已有内容时直接发送
        void PickOrSend()
        {
            if (_files.Count == 0) PickFiles();
            else DoSend();
        }

        // 统一的文件选择入口（任意类型，不按类目细分）
        void PickFiles()
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Multiselect = true;
            dlg.Title = "选择要发送的文件";
            dlg.Filter = "所有文件 (*.*)|*.*";
            if (dlg.ShowDialog(_win) == true && dlg.FileNames.Length > 0) AddPaths(dlg.FileNames);
        }

        // 托盘「选择文件并发送」：先把主界面叫出来，选完文件后有已选设备就直接发
        void TrayPickAndSend()
        {
            ShowMain();
            ShowPage(0);
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Multiselect = true;
            dlg.Title = "选择文件并发送";
            dlg.Filter = "所有文件 (*.*)|*.*";
            if (dlg.ShowDialog(_win) != true || dlg.FileNames.Length == 0) return;
            AddPaths(dlg.FileNames);
            if (_selected.Count > 0) DoSend();
            else Toast("文件已加入待发送，点选设备后按发送");
        }

        // 托盘「粘贴剪贴板并发送」：先把主界面叫出来，再把剪贴板（截图/文件/文本）入队
        void TrayPasteClipboard()
        {
            ShowMain();
            ShowPage(0);
            PasteClipboardAndSend();
        }

        void DoSend()
        {
            List<Peer> targets = new List<Peer>();
            foreach (DeviceVm vm in _devices)
            {
                if (_selected.Contains(vm.Peer.Key)) targets.Add(vm.Peer);
            }
            if (targets.Count == 0)
            {
                Toast("请先点选要发送到的设备");
                return;
            }
            List<SendItem> items = ExpandPaths(_files.Select(x => x.Path).ToArray());
            if (items.Count == 0) return;
            _files.Clear();
            RefreshState();
            _core.SendTo(targets, items);
            Toast("开始发送到 " + targets.Count + " 台设备");
        }

        void PromptSendText()
        {
            ShowOverlay("发送文本", "对方会收到一个 txt 文件", "", true, delegate (string text)
            {
                if (string.IsNullOrEmpty(text.Trim())) return;
                string name = text.Trim();
                if (name.Length > 24) name = name.Substring(0, 24);
                name = Util.SafeName(name.Replace("\r", " ").Replace("\n", " ")) + ".txt";
                string dir = System.IO.Path.Combine(Paths.DataDir, "text");
                try { Directory.CreateDirectory(dir); } catch { }
                string path = System.IO.Path.Combine(dir, name);
                try
                {
                    File.WriteAllText(path, text, new UTF8Encoding(true));
                }
                catch (Exception ex) { Toast("保存失败：" + ex.Message); return; }
                List<SendItem> items = ExpandPaths(new string[] { path });
                if (items.Count == 0) return;
                List<Peer> targets = TargetsOrAsk();
                if (targets.Count == 0) return;
                _core.SendTo(targets, items);
            });
        }

        List<Peer> TargetsOrAsk()
        {
            List<Peer> targets = new List<Peer>();
            foreach (DeviceVm vm in _devices)
            {
                if (_selected.Contains(vm.Peer.Key)) targets.Add(vm.Peer);
            }
            if (targets.Count == 0) Toast("请先点选一台设备，再发送");
            return targets;
        }

        void PromptManualIp()
        {
            ShowOverlay("手动添加设备", "输入对方设备的 IP 地址（同一局域网）", "", false, delegate (string text)
            {
                string ip = text.Trim();
                if (ip.Length == 0) return;
                string url = "http://" + ip + ":" + S.Port + "/api/localsend/v2/info";
                ThreadPool.QueueUserWorkItem(delegate
                {
                    Resp r = Http.Send(url, "GET", null, 1500);
                    if (r.Ok && !string.IsNullOrEmpty(r.Body))
                    {
                        Dictionary<string, object> d = Jx.Obj(Json.Parse(r.Body));
                        if (d != null)
                        {
                            Peer p = Peer.FromJson(d, ip, S.Port);
                            _core.AddPeerExternal(p);
                            _win.Dispatcher.BeginInvoke(new Action(delegate { RefreshDevices(); Toast("已添加 " + p.Alias); }));
                            return;
                        }
                    }
                    _win.Dispatcher.BeginInvoke(new Action(delegate { Toast("没找到该地址上的 LocalSend"); }));
                });
            });
        }

        // ------------------------------------------------ 接收页
        void WireReceivePage()
        {
            _swQuickSave.Checked += delegate { SetQuickSave(true); };
            _swQuickSave.Unchecked += delegate { SetQuickSave(false); };
            _btnAccept.Click += delegate { AcceptPending(); };
            _btnDecline.Click += delegate { DeclinePending(); };
            _btnOpenDest.Click += delegate { OpenFolder(S.Destination); };
            _btnChangeDest.Click += delegate { BrowseDest(); };
        }

        void SetQuickSave(bool on)
        {
            if (_suspend) return;
            S.QuickSave = on;
            _swQuickSave.IsChecked = on;
            _swQuickSave2.IsChecked = on;
            S.Save();
        }

        void SetCopyText(bool on)
        {
            if (_suspend) return;
            S.CopyTextToClipboard = on;
            _swCopyText.IsChecked = on;
            S.Save();
        }

        void SetVerifySum(bool on)
        {
            if (_suspend) return;
            S.VerifyChecksums = on;
            _swVerifySum.IsChecked = on;
            S.Save();
        }

        void SetCreateSum(bool on)
        {
            if (_suspend) return;
            S.CreateChecksums = on;
            _swCreateSum.IsChecked = on;
            S.Save();
        }

        void AcceptPending()
        {
            if (_pending == null) return;
            InSession ses = _pending;
            _pending = null;
            _incomingCard.Visibility = Visibility.Collapsed;
            _sendIncomingHint.Visibility = Visibility.Collapsed;
            ses.Accept();
            if (!_incomingActive.Contains(ses)) _incomingActive.Add(ses);
            ShowPage(1);
            RefreshState();
        }

        void DeclinePending()
        {
            if (_pending == null) return;
            InSession ses = _pending;
            _pending = null;
            _incomingCard.Visibility = Visibility.Collapsed;
            _sendIncomingHint.Visibility = Visibility.Collapsed;
            ses.Decline();
            Toast("已拒绝来自 " + ses.Title + " 的文件");
            RefreshState();
        }

        void OnIncoming(InSession ses)
        {
            if (S.QuickSave)
            {
                ses.Accept();
                if (!_incomingActive.Contains(ses)) _incomingActive.Add(ses);
                RefreshState();
                return;
            }
            _pending = ses;
            ObservableCollection<FileVm> list = new ObservableCollection<FileVm>();
            foreach (InFile f in ses.Files)
            {
                FileVm vm = new FileVm();
                vm.Name = f.Name;
                vm.Meta = Util.Human(f.Size);
                vm.Glyph = Util.GlyphFor(f.Name, false);
                list.Add(vm);
            }
            _incomingFileList.ItemsSource = list;
            _incomingTitle.Text = "收到 " + ses.Files.Count + " 个文件 · " + Util.Human(ses.Total);
            _incomingFrom.Text = "来自 " + ses.Title;
            _incomingCard.Visibility = Visibility.Visible;
            _sendIncomingText.Text = ses.Title + " 想发送 " + ses.Files.Count + " 个文件给你";
            _sendIncomingHint.Visibility = Visibility.Visible;
            if (!_win.IsVisible)
            {
                if (_tray != null) _tray.ShowBalloonTip(2500, "LocalSend S", ses.Title + " 想发送文件给你", Forms.ToolTipIcon.Info);
            }
        }

        // ------------------------------------------------ 设置页
        void WireSettingsPage()
        {
            _txtAlias.LostFocus += delegate { ApplyAlias(); };
            _txtAlias.KeyDown += delegate (object s, KeyEventArgs e) { if (e.Key == Key.Enter) ApplyAlias(); };
            _txtPort.KeyDown += delegate (object s, KeyEventArgs e) { if (e.Key == Key.Enter) ApplyPort(); };
            _txtDest.LostFocus += delegate { ApplyDest(); };
            _txtDest.KeyDown += delegate (object s, KeyEventArgs e) { if (e.Key == Key.Enter) ApplyDest(); };
            _btnBrowseDest2.Click += delegate { BrowseDest(); };
            _swQuickSave2.Checked += delegate { SetQuickSave(true); };
            _swQuickSave2.Unchecked += delegate { SetQuickSave(false); };
            _swCopyText.Checked += delegate { SetCopyText(true); };
            _swCopyText.Unchecked += delegate { SetCopyText(false); };
            _swEncryption.Checked += delegate { SetEncryption(true); };
            _swEncryption.Unchecked += delegate { SetEncryption(false); };
            _swRequirePin.Checked += delegate { SetRequirePin(true); };
            _swRequirePin.Unchecked += delegate { SetRequirePin(false); };
            _swTray.Checked += delegate { S.MinimizeToTray = true; S.Save(); };
            _swTray.Unchecked += delegate { S.MinimizeToTray = false; S.Save(); };
            _swAutoStart.Checked += delegate { SetAutoStart(true); };
            _swAutoStart.Unchecked += delegate { SetAutoStart(false); };
            _swSilent.Checked += delegate { S.SilentStart = true; S.Save(); };
            _swSilent.Unchecked += delegate { S.SilentStart = false; S.Save(); };
            _swSendTo.Checked += delegate { SetSendTo(true); };
            _swSendTo.Unchecked += delegate { SetSendTo(false); };
            _swCardSend.Checked += delegate { SetCardSend(true); };
            _swCardSend.Unchecked += delegate { SetCardSend(false); };
            _swVerifySum.Checked += delegate { SetVerifySum(true); };
            _swVerifySum.Unchecked += delegate { SetVerifySum(false); };
            _swCreateSum.Checked += delegate { SetCreateSum(true); };
            _swCreateSum.Unchecked += delegate { SetCreateSum(false); };
            if (_swUpdate != null)
            {
                _swUpdate.Checked += delegate
                {
                    S.AutoCheckUpdate = true;
                    S.SkipVersion = "";   // 重新开启时把「不再提醒」一起清掉
                    S.Save();
                    CheckUpdates(false);
                };
                _swUpdate.Unchecked += delegate { S.AutoCheckUpdate = false; S.Save(); };
            }
            if (_btnTop != null) _btnTop.Click += delegate { SetAlwaysOnTop(!S.AlwaysOnTop); };
            _txtPin.TextChanged += delegate
            {
                string t = "";
                foreach (char c in _txtPin.Text) if (c >= '0' && c <= '9') t += c;
                if (t != _txtPin.Text) _txtPin.Text = t;
                S.Pin = t;
                S.Save();
            };
            _btnRestart.Click += delegate { _core.RestartServer(); RefreshMe(); RefreshState(); Toast("服务已重启"); };
        }

        void ApplyAlias()
        {
            string v = _txtAlias.Text.Trim();
            if (v.Length == 0) { _txtAlias.Text = S.Alias; return; }
            if (v == S.Alias) return;
            S.Alias = v;
            S.Save();
            RefreshMe();
            _core.RestartServer();
            Toast("设备名称已更新");
        }

        void ApplyPort()
        {
            int port;
            if (!int.TryParse(_txtPort.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                _txtPort.Text = S.Port.ToString(CultureInfo.InvariantCulture);
                Toast("端口需在 1-65535 之间");
                return;
            }
            if (port == S.Port) return;
            S.Port = port;
            S.Save();
            _core.RestartServer();
            RefreshMe();
            Toast("端口已改为 " + port);
        }

        void ApplyDest()
        {
            string v = _txtDest.Text.Trim();
            if (v.Length == 0) { _txtDest.Text = S.Destination; return; }
            if (v == S.Destination) return;
            try { Directory.CreateDirectory(v); } catch { Toast("无法使用该文件夹"); _txtDest.Text = S.Destination; return; }
            S.Destination = v;
            S.Save();
            RefreshMe();
        }

        void BrowseDest()
        {
            Forms.FolderBrowserDialog dlg = new Forms.FolderBrowserDialog();
            dlg.Description = "选择接收文件保存的位置";
            if (dlg.ShowDialog() == Forms.DialogResult.OK)
            {
                S.Destination = dlg.SelectedPath;
                S.Save();
                // 同步回设置页的输入框：之前只刷新了接收页，输入框一直停在旧路径（看起来像"改了没生效"）
                if (_txtDest != null) _txtDest.Text = S.Destination;
                RefreshMe();
                Toast("保存位置已更新");
            }
        }

        // 开机自启动：写 HKCU\Software\Microsoft\Windows\CurrentVersion\Run，便携路径跟着 exe 走
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "LocalSendS";
        // 改名前的旧值，启动时顺手清掉，避免注册表里留两个同名程序的启动项
        const string RunValueOld = "LocalSendSimple";

        // ------------------------------------------------ 资源管理器右键「发送到」菜单
        // 在 %APPDATA%\Microsoft\Windows\SendTo 里放一个指向本 exe 的快捷方式，
        // 之后在资源管理器里右键任何文件/文件夹 → 发送到 → LocalSend S，就能直接送进来
        static string SendToDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.SendTo); } }
        static string SendToLink { get { return System.IO.Path.Combine(SendToDir, "LocalSend S.lnk"); } }

        static object MakeShortcut(string lnk)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return null;
            object shell = Activator.CreateInstance(t);
            return t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
        }

        static bool WriteSendToLink(bool create)
        {
            try
            {
                string lnk = SendToLink;
                if (!create)
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                    return true;
                }
                if (!Directory.Exists(SendToDir)) return false;
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                object sc = MakeShortcut(lnk);
                if (sc == null) return false;
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { exe });
                st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { System.IO.Path.GetDirectoryName(exe) });
                st.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "用 LocalSend S 发送这个文件" });
                st.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { exe + ",0" });
                st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
                return File.Exists(lnk);
            }
            catch (Exception ex) { Diag.W("sendto link failed: " + ex.Message); return false; }
        }

        void SetSendTo(bool on)
        {
            if (_suspend) return;
            S.SendToMenu = on;
            bool ok = WriteSendToLink(on);
            if (!ok) S.SendToMenu = !on;          // 写失败就把开关状态还原，别让界面骗人
            _swSendTo.IsChecked = S.SendToMenu;
            S.Save();
            Toast(ok ? (on ? "已加到右键「发送到」菜单" : "已从右键「发送到」菜单移除") : "「发送到」菜单设置失败");
        }

        // 发送页上的「点卡片直接发」开关：开着点卡片即发，关掉点卡片只选中、再点上面的发送确认
        void SetCardSend(bool on)
        {
            if (_suspend) return;
            S.SendOnCardClick = on;
            S.Save();
            if (_cardSendHint != null) _cardSendHint.Text = on ? "点卡片直接发" : "点卡片先选中";
            RefreshState();
            Toast(on ? "点设备卡片直接发送" : "点设备卡片只选设备，再点「发送」确认");
        }

        // 软件从「LocalSend 简约版」改名为「LocalSend S」：清掉旧名字留下的
        // 「发送到」快捷方式与开机自启动项，免得资源管理器菜单和注册表里各留一份
        static void EnsureNameMigration()
        {
            try
            {
                string[] olds = { "LocalSend 简约版.lnk", "LocalSend 简约版 (2).lnk", "localsend-simple.lnk" };
                foreach (string name in olds)
                {
                    string p = System.IO.Path.Combine(SendToDir, name);
                    if (File.Exists(p)) File.Delete(p);
                }
            }
            catch (Exception ex) { Diag.W("old sendto cleanup failed: " + ex.Message); }
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k != null) k.DeleteValue(RunValueOld, false);
                }
            }
            catch { }
        }

        // 便携版换了目录时，把已有的快捷方式指回当前 exe（不新增、不报错）
        void EnsureSendTo()
        {
            if (S == null || !S.SendToMenu) return;
            try
            {
                string lnk = SendToLink;
                if (!File.Exists(lnk)) { WriteSendToLink(true); return; }
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                object sc = MakeShortcut(lnk);
                if (sc == null) return;
                object target = sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null);
                string cur = target == null ? "" : target.ToString();
                if (!string.Equals(cur, exe, StringComparison.OrdinalIgnoreCase)) WriteSendToLink(true);
            }
            catch (Exception ex) { Diag.W("sendto ensure failed: " + ex.Message); }
        }

        void SetAutoStart(bool on)
        {
            if (_suspend) return;
            S.AutoStart = on;
            bool ok = true;
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) throw new Exception("无法打开注册表启动项");
                    if (on)
                    {
                        string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        k.DeleteValue(RunValueOld, false);
                        k.SetValue(RunValue, "\"" + exe + "\"", Microsoft.Win32.RegistryValueKind.String);
                    }
                    else
                    {
                        k.DeleteValue(RunValue, false);
                    }
                }
            }
            catch (Exception ex)
            {
                ok = false;
                Diag.W("autostart failed: " + ex.Message);
            }
            if (!ok) S.AutoStart = false;
            _swAutoStart.IsChecked = S.AutoStart;
            S.Save();
            Toast(ok ? (on ? "已设为开机自启动" : "已取消开机自启动") : "开机自启动设置失败");
        }

        void SetAlwaysOnTop(bool on)
        {
            if (_suspend) return;
            S.AlwaysOnTop = on;
            S.Save();
            ApplyTopmost();
            Toast(on ? "窗口已置顶，不会被其它窗口盖住" : "已取消窗口置顶");
        }

        void ApplyTopmost()
        {
            try { _win.Topmost = S.AlwaysOnTop; } catch { }
            // 标题栏那枚图钉跟着状态走：置顶时常亮青色
            if (_btnTop != null)
            {
                _btnTop.Foreground = new SolidColorBrush(S.AlwaysOnTop
                    ? Color.FromRgb(0x0B, 0x98, 0x8F)
                    : Color.FromRgb(0x1D, 0x1D, 0x1F));
                _btnTop.ToolTip = S.AlwaysOnTop ? "已置顶，点击取消" : "窗口置顶（总在最前）";
            }
        }

        void SetEncryption(bool on)
        {
            if (_suspend) return;
            S.Encryption = on;
            S.Save();
            _swEncryption.IsChecked = on;
            _core.RestartServer();
            RefreshMe();
            Toast(on ? "已启用加密传输" : "已关闭加密传输");
        }

        void SetRequirePin(bool on)
        {
            if (_suspend) return;
            S.RequirePin = on;
            S.Save();
            _swRequirePin.IsChecked = on;
            _pinRow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        public void ForcePort(int port)
        {
            if (port <= 0 || port > 65535 || port == S.Port) return;
            S.Port = port;
            _core.RestartServer();
            ApplySettingsToUi();
            RefreshMe();
        }

        public void ForceAlias(string alias)
        {
            if (string.IsNullOrEmpty(alias) || alias == S.Alias) return;
            S.Alias = alias;
            _core.RestartServer();
            ApplySettingsToUi();
            RefreshMe();
        }

        void ApplyArgs(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length)
                {
                    int p;
                    if (int.TryParse(args[i + 1], out p) && p > 0 && p < 65536) { S.Port = p; S.Persist = false; }
                }
                if (args[i] == "--alias" && i + 1 < args.Length) { S.Alias = args[i + 1]; S.Persist = false; }
                if (args[i] == "--send" && i + 1 < args.Length) { _autoPaths.Add(args[i + 1]); S.Persist = false; }
                if (args[i] == "--auto" && i + 1 < args.Length) { _autoTo = args[i + 1]; S.Persist = false; }
                if (args[i] == "--page" && i + 1 < args.Length)
                {
                    int pg;
                    if (int.TryParse(args[i + 1], out pg) && pg >= 0 && pg <= 3) _startPage = pg;
                }
                if (args[i] == "--dndtest" && i + 1 < args.Length) _dndTestPath = args[i + 1];
                if (args[i] == "--self") Program.ShowLocalPeers = true;
                if (args[i] == "--debug")
                {
                    Diag.On = true;
                    Diag.FilePath = Path.Combine(Paths.DataDir, "debug.log");
                }
            }
        }

        void ApplySettingsToUi()
        {
            _suspend = true;
            _txtAlias.Text = S.Alias;
            _txtPort.Text = S.Port.ToString(CultureInfo.InvariantCulture);
            _txtDest.Text = S.Destination;
            _txtPin.Text = S.Pin;
            _swQuickSave.IsChecked = S.QuickSave;
            _swQuickSave2.IsChecked = S.QuickSave;
            _swCopyText.IsChecked = S.CopyTextToClipboard;
            _swEncryption.IsChecked = S.Encryption;
            _swRequirePin.IsChecked = S.RequirePin;
            _swTray.IsChecked = S.MinimizeToTray;
            _swAutoStart.IsChecked = S.AutoStart;
            _swSilent.IsChecked = S.SilentStart;
            _swSendTo.IsChecked = S.SendToMenu;
            _swVerifySum.IsChecked = S.VerifyChecksums;
            _swCreateSum.IsChecked = S.CreateChecksums;
            if (_swCardSend != null) _swCardSend.IsChecked = S.SendOnCardClick;
            if (_swUpdate != null) _swUpdate.IsChecked = S.AutoCheckUpdate;
            if (_cardSendHint != null) _cardSendHint.Text = S.SendOnCardClick ? "点卡片直接发" : "点卡片先选中";
            ApplyTopmost();
            _pinRow.Visibility = S.RequirePin ? Visibility.Visible : Visibility.Collapsed;
            _versionText.Text = "LocalSend S " + AppVersion;
            _suspend = false;
        }

        // ------------------------------------------------ 侧栏折叠
        // 窗口变窄（竖屏比例）时自动收起侧栏，变宽后恢复用户自己的选择
        void AutoSidebar()
        {
            double w = _win.ActualWidth;
            if (w <= 0) return;
            if (w < 780)
            {
                if (!_sideCollapsed) { _autoSidebar = true; SetSidebar(true, false); }
            }
            else if (_autoSidebar)
            {
                _autoSidebar = false;
                SetSidebar(S.SidebarCollapsed, false);
            }
            ApplyCardWidth();
        }

        // 设备卡宽度跟着窗口走：宽窗口保持 248，窄窗口自动收窄
        double _cardW = 248;

        void ApplyCardWidth()
        {
            if (_win.ActualWidth <= 200) return;
            double content = _win.ActualWidth - (_sideCollapsed ? 68 : 212) - 56;
            ApplyRowLayout(content < 290);
            double w = Math.Min(248, Math.Max(184, content - 14));
            if (Math.Abs(w - _cardW) < 0.5) return;
            _cardW = w;
            for (int i = 0; i < _devices.Count; i++)
            {
                _devices[i].CardWidth = w;
                _devices[i].Refresh();
            }
        }

        // 窄屏时把“标签 + 输入框”改成上下两行，避免互相压住
        static void SetStacked(Grid g, FrameworkElement ctl, bool narrow)
        {
            if (g == null || ctl == null) return;
            if (narrow)
            {
                Grid.SetRow(ctl, 1);
                Grid.SetColumn(ctl, 0);
                Grid.SetColumnSpan(ctl, 2);
                ctl.Margin = new Thickness(0, 8, 0, 0);
                ctl.HorizontalAlignment = HorizontalAlignment.Right;
            }
            else
            {
                Grid.SetRow(ctl, 0);
                Grid.SetColumn(ctl, 1);
                Grid.SetColumnSpan(ctl, 1);
                ctl.Margin = new Thickness(0);
                ctl.HorizontalAlignment = HorizontalAlignment.Left;
            }
        }

        void ApplyRowLayout(bool narrow)
        {
            if (narrow == _rowsNarrow) return;
            _rowsNarrow = narrow;
            SetStacked(_rowAlias, _txtAlias, narrow);
            SetStacked(_rowPort, _txtPort, narrow);
            SetStacked(_rowDest, _destStack, narrow);
            SetStacked(_pinRow, _txtPin, narrow);
        }

        void SetSidebar(bool collapsed, bool save)
        {
            _sideCollapsed = collapsed;
            if (_sideCol != null) _sideCol.Width = new GridLength(collapsed ? 68 : 212);
            if (_navHeader != null) _navHeader.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            if (_meCard != null) _meCard.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            if (_sideHead != null) _sideHead.Margin = collapsed ? new Thickness(0, 10, 0, 8) : new Thickness(16, 10, 10, 8);
            if (_btnCollapse != null)
            {
                _btnCollapse.HorizontalAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                _btnCollapse.ToolTip = collapsed ? "展开侧栏" : "收起侧栏";
            }
            if (_chev != null)
                _chev.Data = System.Windows.Media.Geometry.Parse(collapsed ? "M9.4 6.2 L15.2 12 L9.4 17.8" : "M14.6 6.2 L8.8 12 L14.6 17.8");
            if (_navRows != null)
            {
                for (int i = 0; i < _navRows.Length; i++)
                {
                    if (_navLabels[i] != null) _navLabels[i].Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
                    if (_navRows[i] != null) _navRows[i].HorizontalAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                    if (_navIcons[i] != null) _navIcons[i].Margin = collapsed ? new Thickness(0) : new Thickness(0, 0, 11, 0);
                    if (_navItems[i] != null) _navItems[i].Height = collapsed ? 42 : 34;
                }
            }
            if (save && S != null) { S.SidebarCollapsed = collapsed; S.Save(); }
            ApplyCardWidth();
        }

        void RefreshMe()
        {
            _meAlias.Text = S.Alias;
            string ip = _core.BestIp;
            _meAddr.Text = "在线 · " + ip + ":" + S.Port;
            _serverAddr.Text = ip + ":" + S.Port;
            _recvDest.Text = S.Destination;
            // 设置页的路径输入框也跟着走（用户正在输入时不覆盖），避免"提示改了、框里还是旧路径"
            if (_txtDest != null && !_txtDest.IsKeyboardFocusWithin) _txtDest.Text = S.Destination;
            _netInfo.Text = ip + " · 端口 " + S.Port + (S.Encryption ? " · HTTPS" : " · HTTP");
            _versionText.Text = "LocalSend S " + AppVersion;
            bool running = _core.Server != null && _core.Server.Running;
            _dot.Set(running ? Color.FromRgb(0x34, 0xC7, 0x59) : Color.FromRgb(0xFF, 0x3B, 0x30));
            _serverState.Text = running ? "接收服务已开启" : "接收服务未启动";
        }

        // ------------------------------------------------ 历史
        void WireHistoryPage()
        {
            _historyList.ItemsSource = _history;
            _btnClearHistory.Click += delegate
            {
                S.History.Clear();
                S.Save();
                FillHistory();
                Toast("记录已清空");
            };
        }

        void FillHistory()
        {
            _history.Clear();
            List<Hist> list = new List<Hist>(S.History);
            list.Reverse();
            foreach (Hist h in list)
            {
                HistoryVm vm = new HistoryVm();
                vm.Name = h.Name;
                vm.Meta = (h.Dir == "out" ? "已发送" : "已接收") + " · " + h.Meta;
                vm.Time = h.Time;
                vm.Glyph = h.Dir == "out" ? "\uE898" : "\uE896";
                _history.Add(vm);
            }
            _historyEmpty.Visibility = _history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ------------------------------------------------ 核心事件
        void HookCore()
        {
            _core.PeersChanged += delegate { _win.Dispatcher.BeginInvoke(new Action(RefreshDevices)); };
            _core.Incoming += delegate (InSession ses) { _win.Dispatcher.BeginInvoke(new Action(delegate { OnIncoming(ses); })); };
            _core.ReceiveDone += delegate (InSession ses) { _win.Dispatcher.BeginInvoke(new Action(delegate { OnReceiveDone(ses); })); };
            _core.TransferStarted += delegate (OutTransfer t) { _win.Dispatcher.BeginInvoke(new Action(delegate { OnTransferStarted(t); })); };
            _core.TransferDone += delegate (OutTransfer t) { _win.Dispatcher.BeginInvoke(new Action(delegate { OnTransferDone(t); })); };
            _core.Toast += delegate (string msg) { _win.Dispatcher.BeginInvoke(new Action(delegate { Toast(msg); })); };
            _core.PinProvider = AskPin;
        }

        string AskPin(OutTransfer t)
        {
            t.Pin = "";
            t.PinWait.Reset();
            _win.Dispatcher.BeginInvoke(new Action(delegate
            {
                ShowOverlay("对方需要 PIN", t.Target.Alias + " 开启了 PIN 保护", "", false, delegate (string text)
                {
                    t.Pin = text.Trim();
                    t.PinWait.Set();
                });
                _ovCancel = delegate { t.PinWait.Set(); };
            }));
            t.PinWait.WaitOne(90000);
            return t.Pin;
        }

        void OnTransferStarted(OutTransfer t)
        {
            _outgoing.Add(t);
            RefreshState();
        }

        void OnTransferDone(OutTransfer t)
        {
            Hist h = new Hist();
            h.Dir = "out";
            h.Name = t.Items.Count > 0 ? t.Items[0].Name : "文件";
            if (t.Items.Count > 1) h.Name += " 等 " + t.Items.Count + " 个文件";
            long total = 0;
            foreach (SendItem it in t.Items) total += it.Size;
            h.Meta = Util.Human(total) + " · → " + (t.Target != null ? t.Target.Alias : "");
            h.Time = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
            h.Glyph = Util.GlyphFor(t.Items.Count > 0 ? t.Items[0].Path : "", false);
            h.Status = t.Status == "已发送" ? "ok" : "fail";
            _core.AddHistory(h);
            FillHistory();

            DispatcherTimer dt = new DispatcherTimer();
            dt.Interval = TimeSpan.FromSeconds(2.5);
            dt.Tick += delegate
            {
                dt.Stop();
                _outgoing.Remove(t);
                RefreshState();
            };
            dt.Start();
            if (t.Status != "已发送") Toast("发送失败：" + t.Status);
        }

        void OnReceiveDone(InSession ses)
        {
            Hist h = new Hist();
            h.Dir = "in";
            h.Name = ses.ShortName();
            if (ses.Files.Count > 1) h.Name += " 等 " + ses.Files.Count + " 个文件";
            h.Meta = Util.Human(ses.Got) + " · ← " + ses.Title;
            h.Time = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
            h.Glyph = Util.GlyphFor(ses.ShortName(), false);
            h.Status = ses.Cancelled ? "fail" : "ok";
            _core.AddHistory(h);
            FillHistory();

            DispatcherTimer dt = new DispatcherTimer();
            dt.Interval = TimeSpan.FromSeconds(2.5);
            dt.Tick += delegate
            {
                dt.Stop();
                _incomingActive.Remove(ses);
                RefreshState();
            };
            dt.Start();
            bool copied = false;
            if (!ses.Cancelled && S.CopyTextToClipboard) copied = CopyReceivedText(ses);
            if (ses.Cancelled) Toast("接收已取消");
            else if (copied) Toast("已保存到 " + S.Destination + "，文本已复制到剪贴板");
            else Toast("已保存到 " + S.Destination);
        }

        // 收到的若是文本类文件，把内容也放进剪贴板（txt 依然照常落盘）
        bool CopyReceivedText(InSession ses)
        {
            foreach (InFile it in ses.Files)
            {
                if (it == null || string.IsNullOrEmpty(it.Saved) || !File.Exists(it.Saved)) continue;
                bool isText = (!string.IsNullOrEmpty(it.Mime) && it.Mime.StartsWith("text/", StringComparison.OrdinalIgnoreCase))
                    || it.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                    || it.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                    || it.Name.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
                if (!isText) continue;
                if (it.Size > 512 * 1024) continue;   // 太大的不塞剪贴板
                string text = null;
                try { text = File.ReadAllText(it.Saved, Encoding.UTF8); } catch { continue; }
                if (string.IsNullOrEmpty(text)) continue;
                if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
                try
                {
                    System.Windows.Clipboard.SetText(text);
                    return true;
                }
                catch { return false; }
            }
            return false;
        }

        void RefreshDevices()
        {
            List<Peer> peers = _core.Snapshot();
            for (int i = peers.Count - 1; i >= 0; i--)
            {
                if (_core.IsSelfPeer(peers[i])) peers.RemoveAt(i);
            }
            peers.Sort(delegate (Peer a, Peer b)
            {
                bool fa = _selected.Contains(a.Key) || _core.IsFavorite(a.Key);
                bool fb = _selected.Contains(b.Key) || _core.IsFavorite(b.Key);
                if (fa != fb) return fa ? -1 : 1;
                return string.Compare(a.Alias, b.Alias, StringComparison.OrdinalIgnoreCase);
            });

            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < peers.Count; i++)
            {
                Peer p = peers[i];
                seen.Add(p.Key);
                DeviceVm found = null;
                foreach (DeviceVm vm in _devices) { if (vm.Peer.Key == p.Key) { found = vm; break; } }
                if (found == null)
                {
                    DeviceVm vm = new DeviceVm();
                    vm.Peer = p;
                    vm.CardWidth = _cardW;
                    vm.IsSelected = _selected.Contains(p.Key);
                    int insertAt = _devices.Count;
                    for (int j = 0; j < _devices.Count; j++)
                    {
                        bool fj = _selected.Contains(_devices[j].Peer.Key) || _core.IsFavorite(_devices[j].Peer.Key);
                        bool fj2 = _selected.Contains(p.Key) || _core.IsFavorite(p.Key);
                        if (fj2 && !fj) { insertAt = j; break; }
                    }
                    _devices.Insert(insertAt, vm);
                }
                else
                {
                    found.Peer = p;
                    found.IsSelected = _selected.Contains(p.Key);
                    found.Refresh();
                }
            }
            for (int i = _devices.Count - 1; i >= 0; i--)
            {
                if (!seen.Contains(_devices[i].Peer.Key)) _devices.RemoveAt(i);
            }
            RefreshState();
        }

        // ------------------------------------------------ 托盘
        void SetupTray()
        {
            try
            {
                byte[] ico = AppCore.GetResource("tray.ico");
                // tray.ico 只含 16~64px 的 BMP 帧：避免 Windows 在通知区域拿到 PNG 帧时画成黑块
                if (ico == null) ico = AppCore.GetResource("app.ico");
                Diag.W("tray ico bytes=" + (ico == null ? -1 : ico.Length));
                if (ico == null) return;
                _tray = new Forms.NotifyIcon();
                // 托盘图标必须取「系统通知区域真正要用的像素尺寸」的帧：
                // 若给 16px 让系统拉伸（Win11 通知区约 24~32px），箭头细节会被拉糊，
                // 视觉上就是一块深色圆点/黑块。
                int trayPx = 24;   // Win11 通知区基准
                try
                {
                    int dpi = GetDpiForWindow(new WindowInteropHelper(_win).Handle);
                    if (dpi >= 144) trayPx = (int)Math.Round(16.0 * dpi / 96.0); // 150%→24, 200%→32, 250%→40
                }
                catch { }
                try
                {
                    int sys = System.Windows.Forms.SystemInformation.SmallIconSize.Width;
                    if (sys > trayPx) trayPx = sys;
                }
                catch { }
                System.Drawing.Size traySize = new System.Drawing.Size(trayPx, trayPx);
                // Icon 对象要留引用：被 GC 回收后通知区图标会变成空白/黑块
                _trayIcon = new System.Drawing.Icon(new MemoryStream(ico), traySize);
                Diag.W("tray icon frame=" + _trayIcon.Width + "x" + _trayIcon.Height + " requested=" + traySize.Width);
                _tray.Icon = _trayIcon;
                _tray.Text = "LocalSend S";
                Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
                menu.Items.Add("选择文件并发送", null, delegate { TrayPickAndSend(); });
                Forms.ToolStripMenuItem trayPaste = new Forms.ToolStripMenuItem("粘贴剪切板并发送");
                trayPaste.Click += delegate { TrayPasteClipboard(); };
                menu.Items.Add(trayPaste);
                menu.Opening += delegate
                {
                    bool has = HasClipboardContent();
                    trayPaste.Enabled = has;
                    trayPaste.Text = has ? "粘贴剪切板并发送" : "粘贴剪切板并发送（剪贴板为空）";
                };
                menu.Items.Add("显示主界面", null, delegate { ShowMain(); });
                menu.Items.Add("退出", null, delegate
                {
                    QuitApp();
                });
                _tray.ContextMenuStrip = menu;
                _tray.DoubleClick += delegate { Diag.W("tray dblclick"); ShowMain(); };
                _tray.Visible = true;
                Diag.W("tray created visible=" + _tray.Visible);
                byte[] wav = AppCore.GetResource("tray.wav");
                if (wav != null)
                {
                    _snd = new System.Media.SoundPlayer(new MemoryStream(wav));
                    _snd.Load();
                    Diag.W("sound loaded=" + wav.Length);
                }
            }
            catch (Exception ex) { Diag.W("tray setup failed: " + ex); }
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(int idAttach, int idAttachTo, bool attach);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);

        void ShowMain()
        {
            _win.Show();
            _win.WindowState = WindowState.Normal;
            _win.Activate();
            // 用 Topmost 抖一下抢前台；但用户开了「窗口置顶」时不能把它关掉
            if (!S.AlwaysOnTop)
            {
                _win.Topmost = true;
                _win.Topmost = false;
            }

            // 强制抢前台：第二次启动时窗口常常只是在后面闪一下
            try
            {
                IntPtr hwnd = new WindowInteropHelper(_win).Handle;
                int pid;
                int fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                int myThread = GetWindowThreadProcessId(hwnd, out pid);
                if (fgThread != myThread) AttachThreadInput(myThread, fgThread, true);
                ShowWindow(hwnd, 9);           // SW_RESTORE
                SetForegroundWindow(hwnd);
                if (fgThread != myThread) AttachThreadInput(myThread, fgThread, false);
            }
            catch { }
        }

        // ------------------------------------------------ 单实例：再次启动时只把已有窗口叫到前台
        EventWaitHandle _showEvent;
        Thread _showListener;

        void StartSingleInstanceListener()
        {
            try
            {
                _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
            }
            catch (Exception ex)
            {
                Diag.W("single-instance event failed: " + ex.Message);
                return;
            }
            _showListener = new Thread(delegate ()
            {
                while (true)
                {
                    try
                    {
                        _showEvent.WaitOne();
                        _win.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            // 第二个实例带来的「发送到」文件：先接过来，再显示窗口
                            List<string> extra = Program.TakeHandoff();
                            ShowMain();
                            if (extra.Count > 0)
                            {
                                ShowPage(0);
                                AddPaths(extra.ToArray());
                            }
                        }));
                    }
                    catch { }
                }
            });
            _showListener.IsBackground = true;
            _showListener.Name = "single-instance-listener";
            _showListener.Start();
        }

        // 点右上角的叉 / Alt+F4：只退到后台（托盘），服务继续跑、继续收文件
        void HideToTray()
        {
            try
            {
                SaveWindowState();
                _win.Hide();
                if (_tray != null) _tray.Visible = true;
                // 退到后台完全静默：不弹 Windows 通知气泡，也不响提示音
            }
            catch { }
        }

        // 退到后台时的提示音已去掉（用户要求彻底静默），保留空实现避免其它调用点报错
        void PlayCue()
        {
        }

        // 真正退出（只从托盘菜单"退出"走这条路）
        void QuitApp()
        {
            _quitting = true;
            if (_tray != null) _tray.Visible = false;
            _win.Close();
        }

        // ------------------------------------------------ 提示 / 弹层
        public void Toast(string msg)
        {
            if (_toast == null) return;
            _toastText.Text = msg;
            _toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        void OpenFolder(string path)
        {
            try { Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        Grid Overlay()
        {
            if (_overlay != null) return _overlay;
            Grid g = new Grid();
            g.Background = new SolidColorBrush(Color.FromArgb(0x26, 0, 0, 0));
            g.Visibility = Visibility.Collapsed;

            Border card = new Border();
            card.Background = Brushes.White;
            card.CornerRadius = new CornerRadius(14);
            card.Width = 400;
            card.Padding = new Thickness(20, 18, 20, 18);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            DropShadowEffect sh = new DropShadowEffect();
            sh.BlurRadius = 30;
            sh.ShadowDepth = 8;
            sh.Opacity = 0.20;
            sh.Color = Colors.Black;
            card.Effect = sh;

            StackPanel sp = new StackPanel();
            _ovTitle = new TextBlock();
            _ovTitle.FontSize = 15;
            _ovTitle.FontWeight = FontWeights.SemiBold;
            _ovTitle.Foreground = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F));
            sp.Children.Add(_ovTitle);

            _ovHint = new TextBlock();
            _ovHint.FontSize = 11;
            _ovHint.Foreground = new SolidColorBrush(Color.FromRgb(0xA1, 0xA1, 0xA6));
            _ovHint.Margin = new Thickness(0, 4, 0, 0);
            _ovHint.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(_ovHint);

            Border inputHost = new Border();
            inputHost.Background = new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF7));
            inputHost.CornerRadius = new CornerRadius(8);
            inputHost.BorderThickness = new Thickness(1);
            inputHost.BorderBrush = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xF0));
            inputHost.Margin = new Thickness(0, 14, 0, 0);
            inputHost.Padding = new Thickness(10, 6, 10, 6);
            _ovInput = new TextBox();
            _ovInput.BorderThickness = new Thickness(0);
            _ovInput.Background = Brushes.Transparent;
            _ovInput.FontSize = 13;
            _ovInput.Foreground = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F));
            _ovInput.CaretBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F));
            _ovInput.AcceptsReturn = false;
            _ovInput.TextWrapping = TextWrapping.Wrap;
            inputHost.Child = _ovInput;
            sp.Children.Add(inputHost);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.HorizontalAlignment = HorizontalAlignment.Right;
            row.Margin = new Thickness(0, 16, 0, 0);

            Button cancel = new Button();
            cancel.Content = "取消";
            cancel.Style = (Style)_win.FindResource("Soft");
            cancel.Margin = new Thickness(0, 0, 8, 0);
            cancel.Click += delegate { HideOverlay(); Action cc = _ovCancel; if (cc != null) cc(); };
            row.Children.Add(cancel);

            _ovOk = new Button();
            _ovOk.Content = "确定";
            _ovOk.Style = (Style)_win.FindResource("Primary");
            _ovOk.Click += delegate
            {
                string v = _ovInput.Text;
                Action<string> cb = _ovCallback;
                HideOverlay();
                if (cb != null) cb(v);
            };
            row.Children.Add(_ovOk);
            sp.Children.Add(row);

            card.Child = sp;
            g.Children.Add(card);
            g.MouseLeftButtonDown += delegate { };
            _ovInput.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && !_ovMulti)
                {
                    string v = _ovInput.Text;
                    Action<string> cb = _ovCallback;
                    HideOverlay();
                    if (cb != null) cb(v);
                }
                else if (e.Key == Key.Escape) { HideOverlay(); Action cc = _ovCancel; if (cc != null) cc(); }
            };
            _win.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && _overlay != null && _overlay.Visibility == Visibility.Visible)
                {
                    HideOverlay();
                    Action cc = _ovCancel;
                    if (cc != null) cc();
                }
            };

            Grid root = El<Grid>("RootGrid");
            Grid.SetRowSpan(g, 2);
            root.Children.Add(g);
            _overlay = g;
            return g;
        }

        void ShowOverlay(string title, string hint, string initial, bool multiline, Action<string> cb)
        {
            Overlay();
            _ovCancel = null;
            _ovTitle.Text = title;
            _ovHint.Text = hint;
            _ovInput.Text = initial ?? "";
            _ovMulti = multiline;
            _ovInput.AcceptsReturn = multiline;
            _ovInput.Height = multiline ? 96 : 22;
            _ovInput.VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center;
            _ovCallback = cb;
            _overlay.Visibility = Visibility.Visible;
            _ovInput.Focus();
            _ovInput.CaretIndex = _ovInput.Text.Length;
        }

        void HideOverlay()
        {
            if (_overlay != null) _overlay.Visibility = Visibility.Collapsed;
        }
    }

    static class Program
    {
        public static Controller Current;
        public static Settings SettingsRef;
        public static bool ShowLocalPeers;
        public static string LogFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "localsend-apple.log");

        // 单实例：同一用户会话里只允许一个主程序
        public const string MutexName = "Local\\LocalSendApple.SingleInstance.v1";
        public const string ShowEventName = "Local\\LocalSendApple.ShowExisting.v1";
        static Mutex _instanceMutex;
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        public static void Log(string msg)
        {
            try { File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + msg + "\r\n", Encoding.UTF8); } catch { }
        }

        // ------------------------------------------------ 资源管理器「发送到」/ 把文件拖到 exe 上
        // 这两种方式启动程序时，命令行里是裸路径（"C:\a.txt" 或 "C:\文件夹"），没有 -- 开关。
        public static string PendingOpenFile { get { return System.IO.Path.Combine(Paths.DataDir, "pending-open.txt"); } }

        public static List<string> ArgPaths(string[] args)
        {
            List<string> list = new List<string>();
            if (args == null) return list;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i] == null ? "" : args[i];
                // 自己的开关连同它的取值一起跳过，别把取值当成文件
                if (a == "--port" || a == "--alias" || a == "--send" || a == "--auto"
                    || a == "--page" || a == "--data" || a == "--dndtest")
                {
                    i++;
                    continue;
                }
                if (a.StartsWith("--", StringComparison.Ordinal)) continue;
                string p = a.Trim('"', '\'');
                try
                {
                    if (File.Exists(p) || Directory.Exists(p)) list.Add(p);
                }
                catch { }
            }
            return list;
        }

        // 已经有主程序在跑：这次的路径先写进交接文件，再叫醒主程序去读
        public static void WriteHandoff(List<string> paths)
        {
            if (paths == null || paths.Count == 0) return;
            try
            {
                Paths.Ensure();
                File.AppendAllLines(PendingOpenFile, paths.ToArray(), Encoding.UTF8);
            }
            catch (Exception ex) { Log("handoff write " + ex.Message); }
        }

        public static List<string> TakeHandoff()
        {
            List<string> list = new List<string>();
            try
            {
                if (!File.Exists(PendingOpenFile)) return list;
                foreach (string line in File.ReadAllLines(PendingOpenFile, Encoding.UTF8))
                {
                    string p = line == null ? "" : line.Trim();
                    if (p.Length == 0) continue;
                    if (File.Exists(p) || Directory.Exists(p)) list.Add(p);
                }
                File.Delete(PendingOpenFile);
            }
            catch (Exception ex) { Log("handoff read " + ex.Message); }
            return list;
        }

        public static bool IsFavoriteStatic(string key)
        {
            Settings s = SettingsRef;
            if (s == null) return false;
            return s.Favorites.Contains(key);
        }

        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--data" && i + 1 < args.Length) Paths.DataDir = args[i + 1];
                }
                AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
                {
                    Log("UNHANDLED " + e.ExceptionObject);
                };

                // 「发送到」/ 拖到 exe 上带来的文件与文件夹
                List<string> dropPaths = ArgPaths(args);

                // 单实例：已经有主程序在跑，就把它的窗口叫到前台，自己直接退出
                bool createdNew = true;
                try
                {
                    _instanceMutex = new Mutex(true, MutexName, out createdNew);
                }
                catch (Exception ex) { Log("mutex " + ex.Message); createdNew = true; }

                if (!createdNew)
                {
                    if (dropPaths.Count > 0) WriteHandoff(dropPaths);   // 把文件交接给已运行的实例
                    try { AllowSetForegroundWindow(-1); } catch { }   // ASFW_ANY：把前台权限交给已存在的实例
                    try
                    {
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName)) ev.Set();
                    }
                    catch (Exception ex) { Log("show event " + ex.Message); }
                    return;
                }

                Application app = new Application();
                // 退出统一走托盘「退出」：窗口 Close 时再显式 Shutdown。
                // 换成 OnExplicitShutdown 之后，静默启动时压根不 Show 窗口也不会自己退出
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                Window win = LoadWindow();
                Controller c = new Controller(win, args);
                app.MainWindow = win;

                // 静默启动：从头就不显示窗口（以前是 Run 显示之后再 Hide，屏幕上会闪一下）
                // 带着文件启动（发送到 / 拖到 exe）时照常显示窗口，否则用户看不到文件进队
                Settings sset = Program.SettingsRef;
                bool silent = sset != null && sset.SilentStart && dropPaths.Count == 0;
                Log("silent check=" + (sset == null ? "null" : sset.SilentStart.ToString())
                    + " drop=" + dropPaths.Count + " silent=" + silent);
                if (silent) Log("silent start -> tray only (window not shown)");
                else win.Show();

                app.Run();
            }
            catch (Exception ex)
            {
                Log("FATAL " + ex);
                MessageBox.Show(ex.ToString(), "LocalSend S 启动失败");
            }
        }

        static Window LoadWindow()
        {
            System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream("ui.xaml"))
            {
                if (s == null) throw new Exception("缺少 ui.xaml 资源");
                using (XmlReader reader = XmlReader.Create(s))
                {
                    return (Window)XamlReader.Load(reader);
                }
            }
        }
    }
}






