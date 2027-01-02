using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace LSApple
{
    static class Paths
    {
        public static string AppDir = AppDomain.CurrentDomain.BaseDirectory;
        public static string DataDir = System.IO.Path.Combine(AppDir, "data");

        public static string SettingsFile { get { return System.IO.Path.Combine(DataDir, "settings.json"); } }

        public static void Ensure()
        {
            MigrateLegacy();   // 先迁移旧的 data-apple，成功则整目录改名成 data
            try { Directory.CreateDirectory(DataDir); } catch { }
        }

        // 旧版数据目录叫 data-apple，首次运行时把内容搬到 data（保留用户已有设置，并清掉旧目录）
        static void MigrateLegacy()
        {
            try
            {
                string oldDir = System.IO.Path.Combine(AppDir, "data-apple");
                if (!Directory.Exists(oldDir)) return;
                if (!Directory.Exists(DataDir))
                {
                    try { Directory.Move(oldDir, DataDir); return; }
                    catch { try { Directory.CreateDirectory(DataDir); } catch { } }
                }
                bool allCopied = true;
                try
                {
                    foreach (string f in Directory.GetFiles(oldDir))
                    {
                        string dest = System.IO.Path.Combine(DataDir, System.IO.Path.GetFileName(f));
                        if (File.Exists(dest)) continue;
                        try { File.Copy(f, dest); } catch { allCopied = false; }
                    }
                }
                catch { allCopied = false; }
                if (allCopied) { try { Directory.Delete(oldDir, true); } catch { } }
            }
            catch { }
        }
    }

    class Hist
    {
        public string Dir = "in";
        public string Name = "";
        public string Meta = "";
        public string Time = "";
        public string Glyph = "\uE8A5";
        public string Status = "ok";
    }

    class Settings
    {
        public string Alias = "";
        public string Destination = "";
        public int Port = 53317;
        public bool QuickSave = true;
        // 收到文本类文件时，同时把内容写进本机剪贴板
        public bool CopyTextToClipboard = true;
        public bool RequirePin = false;
        public string Pin = "";
        // 收文件时验证对方给出的 SHA-256，不一致就丢弃并报错
        public bool VerifyChecksums = true;
        // 发文件前先算好 SHA-256 写进协议，让对方也能校验
        public bool CreateChecksums = false;
        public bool Encryption = true;
        public bool MinimizeToTray = true;
        // 跟随系统启动（写 HKCU\...\Run）
        public bool AutoStart = false;
        // 静默启动：启动时不弹主窗口，直接驻留托盘
        public bool SilentStart = false;
        // 主窗口置顶（总在最前）
        public bool AlwaysOnTop = false;
        // 关掉窗口 / 缩到托盘时是否弹提示（气泡 + 提示音），默认不提示
        public bool CloseTip = false;
        // 在资源管理器右键「发送到」菜单里放一个指向本程序的快捷方式，选中文件即可送进来
        public bool SendToMenu = true;
        // 待发送里已有文件时，点设备卡片就直接发（关掉则点卡片只选中，还要再点上面的「发送」确认一次）
        public bool SendOnCardClick = true;
        // 启动后自动去 GitHub 看有没有新版本
        public bool AutoCheckUpdate = true;
        // 用户点过「不再提醒」的版本号，这个版本不再弹窗
        public string SkipVersion = "";
        public bool SidebarCollapsed = false;
        public string Fingerprint = "";
        public List<string> Favorites = new List<string>();
        public List<Hist> History = new List<Hist>();
        public double W = 1000, H = 700, X = -1, Y = -1;
        public bool Persist = true;

        public static Settings Load()
        {
            Paths.Ensure();   // 先把数据目录建好 / 迁移旧目录，再读设置
            Settings s = new Settings();
            bool loaded = false;
            try
            {
                if (File.Exists(Paths.SettingsFile))
                {
                    string txt = File.ReadAllText(Paths.SettingsFile, Encoding.UTF8);
                    Dictionary<string, object> d = Jx.Obj(Json.Parse(txt));
                    if (d != null)
                    {
                        s.Alias = Jx.Str(d, "alias");
                        s.Destination = Jx.Str(d, "destination");
                        long port = Jx.Lng(d, "port");
                        if (port > 0 && port < 65536) s.Port = (int)port;
                        s.QuickSave = Jx.Bool(d, "quickSave");
                        s.CopyTextToClipboard = d.ContainsKey("copyTextToClipboard") ? Jx.Bool(d, "copyTextToClipboard") : true;
                        s.RequirePin = Jx.Bool(d, "requirePin");
                        s.Pin = Jx.Str(d, "pin");
                        s.VerifyChecksums = d.ContainsKey("verifyChecksums") ? Jx.Bool(d, "verifyChecksums") : true;
                        s.CreateChecksums = d.ContainsKey("createChecksums") ? Jx.Bool(d, "createChecksums") : false;
                        s.Encryption = Jx.Bool(d, "encryption");
                        s.MinimizeToTray = Jx.Bool(d, "minimizeToTray");
                        s.AutoStart = Jx.Bool(d, "autoStart");
                        s.SilentStart = Jx.Bool(d, "silentStart");
                        s.AlwaysOnTop = Jx.Bool(d, "alwaysOnTop");
                        s.CloseTip = Jx.Bool(d, "closeTip");
                        s.SendToMenu = d.ContainsKey("sendToMenu") ? Jx.Bool(d, "sendToMenu") : true;
                        s.SendOnCardClick = d.ContainsKey("sendOnCardClick") ? Jx.Bool(d, "sendOnCardClick") : true;
                        s.AutoCheckUpdate = d.ContainsKey("autoCheckUpdate") ? Jx.Bool(d, "autoCheckUpdate") : true;
                        s.SkipVersion = Jx.Str(d, "skipVersion");
                        s.SidebarCollapsed = Jx.Bool(d, "sidebarCollapsed");
                        s.Fingerprint = Jx.Str(d, "fingerprint");
                        double w = Jx.Lng(d, "w");
                        double h = Jx.Lng(d, "h");
                        if (w > 300 && w < 6000) s.W = w;
                        if (h > 400 && h < 6000) s.H = h;
                        s.X = Jx.Lng(d, "x");
                        s.Y = Jx.Lng(d, "y");
                        List<object> fav = Jx.Arr(d.ContainsKey("favorites") ? d["favorites"] : null);
                        if (fav != null) foreach (object o in fav) { string v = o as string; if (!string.IsNullOrEmpty(v)) s.Favorites.Add(v); }
                        List<object> hist = Jx.Arr(d.ContainsKey("history") ? d["history"] : null);
                        if (hist != null)
                        {
                            foreach (object o in hist)
                            {
                                Dictionary<string, object> hh = Jx.Obj(o);
                                if (hh == null) continue;
                                Hist item = new Hist();
                                item.Dir = Jx.Str(hh, "dir");
                                item.Name = Jx.Str(hh, "name");
                                item.Meta = Jx.Str(hh, "meta");
                                item.Time = Jx.Str(hh, "time");
                                item.Glyph = Jx.Str(hh, "glyph");
                                item.Status = Jx.Str(hh, "status");
                                s.History.Add(item);
                            }
                        }
                        loaded = true;
                    }
                }
            }
            catch { }

            if (!loaded) ImportLocalSend(s);

            if (string.IsNullOrEmpty(s.Alias)) s.Alias = DeviceDefaultName();
            if (string.IsNullOrEmpty(s.Destination) || !Directory.Exists(s.Destination))
                s.Destination = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (string.IsNullOrEmpty(s.Fingerprint)) s.Fingerprint = Util.RandHex(16);
            if (s.History.Count > 300) s.History.RemoveRange(0, s.History.Count - 300);
            return s;
        }

        // 默认设备名按本机型号取（品牌 + 型号），读到 BIOS 占位值就退回计算机名。
        // 例：Micro-Star MS-7B93 -> "MSI MS-7B93"；LENOVO 20XW -> "Lenovo 20XW"。
        static string DeviceDefaultName()
        {
            string manu = "", model = "", family = "";
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                {
                    if (k != null)
                    {
                        manu = ((k.GetValue("SystemManufacturer") as string) ?? "").Trim();
                        model = ((k.GetValue("SystemProductName") as string) ?? "").Trim();
                        family = ((k.GetValue("SystemFamily") as string) ?? "").Trim();
                    }
                }
            }
            catch { }

            if (JunkName(manu)) manu = "";
            if (JunkName(model)) model = "";
            if (JunkName(family)) family = "";

            // 型号是占位值时，族名往往更像机型（部分商务本把机型写在 SystemFamily）
            if (model.Length == 0 && family.Length > 0) model = family;
            if (model.Length == 0) return Environment.MachineName;

            string brand = BrandName(manu);
            string name = model;
            if (brand.Length > 0 && model.IndexOf(brand, StringComparison.OrdinalIgnoreCase) < 0)
                name = brand + " " + model;
            if (name.Length > 48) name = name.Substring(0, 48).Trim();
            return name;
        }

        // BIOS 里这些是厂商没填时留下的占位文本，不能当型号用
        static bool JunkName(string v)
        {
            if (string.IsNullOrEmpty(v)) return true;
            string s = v.Trim().ToLowerInvariant();
            switch (s)
            {
                case "system product name":
                case "system version":
                case "system family":
                case "to be filled by o.e.m.":
                case "to be filled by oem":
                case "default string":
                case "oem":
                case "not specified":
                case "unknown":
                case "none":
                    return true;
            }
            return s.Length < 2;
        }

        // 厂商全称归一成常见短名，方便和型号拼在一起
        static string BrandName(string manu)
        {
            string m = (manu ?? "").ToLowerInvariant();
            if (m.Length == 0) return "";
            if (m.Contains("micro-star") || m.Contains("msi")) return "MSI";
            if (m.Contains("asustek") || m.Contains("asus")) return "ASUS";
            if (m.Contains("lenovo")) return "Lenovo";
            if (m.Contains("thinkpad")) return "ThinkPad";
            if (m.Contains("dell")) return "Dell";
            if (m.Contains("hewlett") || m == "hp" || m.Contains("hp inc")) return "HP";
            if (m.Contains("huawei")) return "HUAWEI";
            if (m.Contains("honor")) return "HONOR";
            if (m.Contains("gigabyte")) return "GIGABYTE";
            if (m.Contains("acer")) return "Acer";
            if (m.Contains("toshiba") || m.Contains("dynabook")) return "TOSHIBA";
            if (m.Contains("samsung")) return "Samsung";
            if (m.Contains("razer")) return "Razer";
            if (m.Contains("apple")) return "Apple";
            if (m.Contains("microsoft")) return "Microsoft";
            if (m.Contains("xiaomi") || m.Contains("redmi")) return "Xiaomi";
            if (m.Contains("mechrevo") || m.Contains("机械革命")) return "MECHREVO";
            if (m.Contains("hasee") || m.Contains("神舟")) return "Hasee";
            if (m.Contains("chuwi")) return "CHUWI";
            // 其它厂商：去掉公司后缀，取第一个词
            string clean = manu.Replace("Inc.", "").Replace("INC.", "").Replace("Corporation", "")
                              .Replace("Co., Ltd.", "").Replace("Co.,Ltd.", "").Replace("COMPUTER INC.", "")
                              .Replace("Computer Inc.", "").Replace("Ltd.", "").Replace(",", " ").Trim();
            int sp = clean.IndexOf(' ');
            if (sp > 0) clean = clean.Substring(0, sp);
            return clean;
        }

        static void ImportLocalSend(Settings s)
        {
            try
            {
                string p = System.IO.Path.Combine(Paths.AppDir, "settings.json");
                if (!File.Exists(p)) return;
                Dictionary<string, object> d = Jx.Obj(Json.Parse(File.ReadAllText(p, Encoding.UTF8)));
                if (d == null) return;
                string alias = Jx.Str(d, "flutter.ls_alias");
                if (!string.IsNullOrEmpty(alias)) s.Alias = alias;
                string dest = Jx.Str(d, "flutter.ls_destination");
                if (!string.IsNullOrEmpty(dest)) s.Destination = dest;
                long port = Jx.Lng(d, "flutter.ls_port");
                if (port > 0 && port < 65536) s.Port = (int)port;
                s.QuickSave = string.Equals(Jx.Str(d, "flutter.ls_quick_save"), "on", StringComparison.OrdinalIgnoreCase);
                string tray = Jx.Str(d, "flutter.ls_minimize_to_tray");
                if (!string.IsNullOrEmpty(tray)) s.MinimizeToTray = string.Equals(tray, "true", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
        }

        public void Save()
        {
            if (!Persist) return;
            Paths.Ensure();
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n");
            sb.Append("  ").Append(Json.P("alias", Alias)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("destination", Destination)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("port", Port)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("quickSave", QuickSave)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("copyTextToClipboard", CopyTextToClipboard)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("requirePin", RequirePin)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("verifyChecksums", VerifyChecksums)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("createChecksums", CreateChecksums)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("pin", Pin)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("encryption", Encryption)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("minimizeToTray", MinimizeToTray)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("autoStart", AutoStart)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("silentStart", SilentStart)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("alwaysOnTop", AlwaysOnTop)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("closeTip", CloseTip)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("sendToMenu", SendToMenu)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("sendOnCardClick", SendOnCardClick)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("autoCheckUpdate", AutoCheckUpdate)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("skipVersion", SkipVersion)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("sidebarCollapsed", SidebarCollapsed)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("fingerprint", Fingerprint)).Append(",\r\n");
            sb.Append("  ").Append(Json.P("w", (long)Math.Round(W))).Append(",\r\n");
            sb.Append("  ").Append(Json.P("h", (long)Math.Round(H))).Append(",\r\n");
            sb.Append("  ").Append(Json.P("x", (long)Math.Round(X))).Append(",\r\n");
            sb.Append("  ").Append(Json.P("y", (long)Math.Round(Y))).Append(",\r\n");
            sb.Append("  \"favorites\": [");
            for (int i = 0; i < Favorites.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(Json.Q(Favorites[i]));
            }
            sb.Append("],\r\n  \"history\": [");
            for (int i = 0; i < History.Count; i++)
            {
                Hist h = History[i];
                if (i > 0) sb.Append(",");
                sb.Append("\r\n    {");
                sb.Append(Json.P("dir", h.Dir)).Append(",");
                sb.Append(Json.P("name", h.Name)).Append(",");
                sb.Append(Json.P("meta", h.Meta)).Append(",");
                sb.Append(Json.P("time", h.Time)).Append(",");
                sb.Append(Json.P("glyph", h.Glyph)).Append(",");
                sb.Append(Json.P("status", h.Status));
                sb.Append("}");
            }
            sb.Append("]\r\n}\r\n");
            try { File.WriteAllText(Paths.SettingsFile, sb.ToString(), new UTF8Encoding(true)); } catch { }
        }
    }

    // ====================================================== 传输对象
    class SendItem
    {
        public string Path = "";
        public string Name = "";
        public string Mime = "application/octet-stream";
        public long Size;
    }

    abstract class VmBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Raise(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h == null) return;
            Dispatcher d = Application.Current != null ? Application.Current.Dispatcher : null;
            if (d != null && !d.CheckAccess()) d.BeginInvoke(new Action(delegate { h(this, new PropertyChangedEventArgs(name)); }));
            else h(this, new PropertyChangedEventArgs(name));
        }
    }

    class OutTransfer : VmBase
    {
        public Peer Target;
        public List<SendItem> Items = new List<SendItem>();
        public string Pin = "";
        public string Id = Util.RandHex(6);
        public volatile bool Cancelled;
        public ManualResetEvent PinWait = new ManualResetEvent(false);

        string _status = "准备中…";
        double _percent;
        long _total;
        long _sent;
        DateTime _start = DateTime.Now;

        public string Title { get { return "→ " + (Target != null ? Target.Alias : "设备"); } }

        public string Status { get { return _status; } }

        public double Percent
        {
            get { return _percent; }
        }

        public void SetStatus(string s)
        {
            _status = s;
            Raise("Status");
        }

        public void SetTotal(long total) { _total = total; _sent = 0; _start = DateTime.Now; }

        public void AddProgress(long delta)
        {
            _sent += delta;
            if (_total <= 0) _percent = 0;
            else _percent = Math.Min(99.5, _sent * 100.0 / _total);
            double sec = Math.Max(0.4, (DateTime.Now - _start).TotalSeconds);
            double speed = _sent / sec;
            _status = string.Format(CultureInfo.InvariantCulture, "{0:0} · {1}/s", _percent, Util.Human((long)speed));
            Raise("Percent");
            Raise("Status");
        }

        public void Complete(string s)
        {
            _percent = 100;
            _status = s;
            Raise("Percent");
            Raise("Status");
        }
    }

    class InFile
    {
        public string Id = "";
        public string Name = "";
        public string Mime = "";
        public string Sha = "";
        public string Token = "";
        public long Size;
        public long Got;
        public string Saved = "";
    }

    class InSession : VmBase
    {
        public string Id = "";
        public Peer From;
        public List<InFile> Files = new List<InFile>();
        public int Decision;           // 0 待定, 1 接受, 2 拒绝
        public ManualResetEvent Wait = new ManualResetEvent(false);
        public volatile bool Cancelled;
        public bool DoneNotified;
        public DateTime Created = DateTime.Now;
        public long Total;
        public long Got;

        public string Title { get { return From != null ? From.Alias : "未知设备"; } }

        public string Status
        {
            get
            {
                if (Cancelled) return "对方已取消";
                if (Decision == 2) return "已拒绝";
                if (Decision == 0) return "等待确认";
                double p = Total > 0 ? Got * 100.0 / Total : 0;
                return string.Format(CultureInfo.InvariantCulture, "{0:0}% · {1}/{2}", Math.Min(p, 100), Util.Human(Got), Util.Human(Total));
            }
        }

        public double Percent { get { return Total > 0 ? Math.Min(100, Got * 100.0 / Total) : 0; } }

        public void Touch()
        {
            Raise("Status");
            Raise("Percent");
        }

        public void Accept()
        {
            Decision = 1;
            Wait.Set();
        }

        public void Decline()
        {
            Decision = 2;
            Wait.Set();
        }

        public string ShortName()
        {
            if (Files.Count == 0) return "文件";
            return Files[0].Name;
        }
    }

    // ====================================================== 核心
    class AppCore
    {
        public Settings S;
        public X509Certificate2 Cert;
        public string CertFp = "";
        public MiniHttpServer Server;
        public Discovery Disc;
        public int ActivePort;

        readonly object _lock = new object();
        readonly Dictionary<string, Peer> _peers = new Dictionary<string, Peer>();
        readonly Dictionary<string, InSession> _sessions = new Dictionary<string, InSession>();
        Timer _timer;
        readonly HashSet<string> _scanning = new HashSet<string>();
        DateTime _lastScan = DateTime.MinValue;

        public event Action PeersChanged;
        public event Action<InSession> Incoming;
        public event Action<InSession> ReceiveDone;
        public event Action<OutTransfer> TransferStarted;
        public event Action<OutTransfer> TransferDone;
        public event Action<string> Toast;
        public Func<OutTransfer, string> PinProvider;

        public List<string> LocalIp = new List<string>();

        public string BestIp
        {
            get
            {
                if (LocalIp.Count == 0) return "未连接网络";
                foreach (string ip in LocalIp) if (ip.StartsWith("192.168.")) return ip;
                foreach (string ip in LocalIp) if (ip.StartsWith("10.")) return ip;
                foreach (string ip in LocalIp) if (ip.StartsWith("172.")) return ip;
                return LocalIp[0];
            }
        }

        static void SortIps(List<string> list)
        {
            list.Sort(delegate (string a, string b)
            {
                int sa = IpRank(a);
                int sb = IpRank(b);
                if (sa != sb) return sa - sb;
                return string.Compare(a, b, StringComparison.Ordinal);
            });
        }

        static int IpRank(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return 9;
            if (ip.StartsWith("192.168.")) return 0;
            if (ip.StartsWith("10.")) return 1;
            if (ip.StartsWith("172.")) return 2;
            if (ip.StartsWith("169.254.")) return 4;
            return 3;
        }

        public void Start()
        {
            Http.Init();
            LocalIp = Discovery.LocalIPv4(); SortIps(LocalIp);

            if (Cert == null)
            {
                try
                {
                    byte[] raw = LoadResource("ls.pfx");
                    Cert = new X509Certificate2(raw, "localsendapple", X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet);
                    CertFp = Util.Sha256Hex(Cert.RawData);
                }
                catch { }
            }
            Http.ClientCert = Cert;

            Server = new MiniHttpServer();
            Server.Handler = HandleRequest;
            bool bound = false;
            for (int off = 0; off < 10 && !bound; off++)
            {
                int p = S.Port + off;
                if (p > 65535) break;
                try
                {
                    Server.Start(p, Cert);
                    bound = true;
                    ActivePort = p;
                    if (off > 0)
                    {
                        int old = S.Port;
                        S.Port = p;
                        RaiseToast("端口 " + old + " 已被占用，已改用 " + p);
                    }
                }
                catch { }
            }
            if (!bound) RaiseToast("端口 " + S.Port + " 无法监听，请在设置里换一个端口");

            Disc = new Discovery();
            Disc.BuildAnnounce = delegate { return MyInfoJson(true); };
            Disc.OnAnnounce = OnAnnounce;
            Disc.Start(S.Port);

            Disc.Announce();
            _timer = new Timer(OnTimer, null, 4000, 4000);
        }

        public void Stop()
        {
            try { if (_timer != null) _timer.Dispose(); } catch { }
            _timer = null;
            try { if (Disc != null) Disc.Stop(); } catch { }
            try { if (Server != null) Server.Stop(); } catch { }
        }

        public void RestartServer()
        {
            int previous = ActivePort;
            try { if (Disc != null) Disc.Stop(); } catch { }
            try { if (Server != null) Server.Stop(); } catch { }
            LocalIp = Discovery.LocalIPv4(); SortIps(LocalIp);
            Server = new MiniHttpServer();
            Server.Handler = HandleRequest;
            bool ok = false;
            try { Server.Start(S.Port, Cert); ok = true; ActivePort = S.Port; }
            catch { }
            if (!ok && previous > 0 && previous != S.Port)
            {
                int want = S.Port;
                try
                {
                    Server.Start(previous, Cert);
                    ok = true;
                    ActivePort = previous;
                    S.Port = previous;
                    RaiseToast("端口 " + want + " 已被占用，保留原端口 " + previous);
                }
                catch { }
            }
            if (!ok) RaiseToast("端口 " + S.Port + " 无法监听，请在设置里换一个端口");
            Disc = new Discovery();
            Disc.BuildAnnounce = delegate { return MyInfoJson(true); };
            Disc.OnAnnounce = OnAnnounce;
            Disc.Start(S.Port);
            Disc.Announce();
        }

        void OnTimer(object state)
        {
            try
            {
                if (Disc != null) Disc.Announce();
                PurgePeers();
                MaybeScan();
                CleanSessions();
            }
            catch { }
        }

        void RaiseToast(string msg)
        {
            Action<string> h = Toast;
            if (h != null) h(msg);
        }

        // ------------------------------------------------ 身份
        public string MyFingerprint
        {
            get { return S.Encryption && !string.IsNullOrEmpty(CertFp) ? CertFp : S.Fingerprint; }
        }

        public string MyProtocol
        {
            get { return S.Encryption && Cert != null ? "https" : "http"; }
        }

        public string MyInfoJson(bool announce)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append(Json.P("alias", S.Alias)).Append(",");
            sb.Append(Json.P("version", "2.1")).Append(",");
            sb.Append(Json.P("deviceModel", "Windows")).Append(",");
            sb.Append(Json.P("deviceType", "desktop")).Append(",");
            sb.Append(Json.P("fingerprint", MyFingerprint)).Append(",");
            sb.Append(Json.P("port", S.Port)).Append(",");
            sb.Append(Json.P("protocol", MyProtocol)).Append(",");
            sb.Append("\"download\":false");
            if (announce) sb.Append(",\"announce\":true");
            sb.Append("}");
            return sb.ToString();
        }

        // ------------------------------------------------ 本机识别（不把自己当“附近设备”）
        static HashSet<string> _localIps;
        static DateTime _localIpsAt = DateTime.MinValue;

        public static HashSet<string> LocalIps()
        {
            HashSet<string> cached = _localIps;
            if (cached != null && (DateTime.Now - _localIpsAt).TotalSeconds < 30) return cached;
            HashSet<string> ips = new HashSet<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        IPAddress a = ua.Address;
                        if (a != null && a.AddressFamily == AddressFamily.InterNetwork) ips.Add(a.ToString());
                    }
                }
            }
            catch { }
            ips.Add("127.0.0.1");
            ips.Add("localhost");
            _localIps = ips;
            _localIpsAt = DateTime.Now;
            return ips;
        }

        public bool IsSelfPeer(Peer p)
        {
            if (p == null) return true;
            if (string.IsNullOrEmpty(p.Ip)) return true;
            if (!string.IsNullOrEmpty(p.Fingerprint) && p.Fingerprint == MyFingerprint) return true;
            if (!Program.ShowLocalPeers && LocalIps().Contains(p.Ip)) return true;
            return false;
        }

        static byte[] LoadResource(string name)        {
            System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    return ms.ToArray();
                }
            }
        }

        public static byte[] GetResource(string name) { return LoadResource(name); }

        // ------------------------------------------------ 设备簿
        public List<Peer> Snapshot()
        {
            lock (_lock) return _peers.Values.ToList();
        }

        public Peer FindPeer(string key)
        {
            lock (_lock)
            {
                Peer p;
                if (_peers.TryGetValue(key, out p)) return p;
            }
            return null;
        }

        void AddPeer(Peer p)
        {
            if (p == null) return;
            if (string.IsNullOrEmpty(p.Ip)) return;
            if (IsSelfPeer(p)) return;
            bool changed = false;
            lock (_lock)
            {
                Peer old;
                string key = p.Key;
                if (_peers.TryGetValue(key, out old))
                {
                    if (old.Ip != p.Ip || old.Alias != p.Alias || old.Protocol != p.Protocol || old.DeviceType != p.DeviceType) changed = true;
                    // 同一设备可能通过多块网卡被发现，保留更“像局域网”的那个地址
                    old.Ip = IpRank(p.Ip) <= IpRank(old.Ip) ? p.Ip : old.Ip;
                    old.Alias = p.Alias;
                    old.Protocol = p.Protocol;
                    old.Port = p.Port;
                    old.DeviceType = p.DeviceType;
                    old.DeviceModel = p.DeviceModel;
                    old.Version = p.Version;
                    old.Fingerprint = p.Fingerprint;
                    old.Seen = DateTime.Now;
                }
                else
                {
                    _peers[key] = p;
                    changed = true;
                }
            }
            if (changed)
            {
                Action h = PeersChanged;
                if (h != null) h();
            }
        }

        void PurgePeers()
        {
            bool changed = false;
            lock (_lock)
            {
                List<string> dead = new List<string>();
                foreach (KeyValuePair<string, Peer> kv in _peers)
                {
                    bool fav = S.Favorites.Contains(kv.Key);
                    if (!fav && (DateTime.Now - kv.Value.Seen).TotalSeconds > 40) dead.Add(kv.Key);
                }
                foreach (string k in dead) { _peers.Remove(k); changed = true; }
            }
            if (changed)
            {
                Action h = PeersChanged;
                if (h != null) h();
            }
        }

        void OnAnnounce(string ip, int port, string json)
        {
            Dictionary<string, object> d = Jx.Obj(Json.Parse(json));
            if (d == null) return;
            string fp = Jx.Str(d, "fingerprint");
            if (!string.IsNullOrEmpty(fp) && fp == MyFingerprint) return;
            Peer p = Peer.FromJson(d, ip, S.Port);
            AddPeer(p);
            if (Jx.Bool(d, "announce"))
            {
                Peer target = p;
                ThreadPool.QueueUserWorkItem(delegate { RegisterTo(target); });
            }
        }

        void RegisterTo(Peer p)
        {
            try
            {
                if (p.Protocol == "https") Http.SetExpectedFingerprint(p.Fingerprint);
                else Http.SetExpectedFingerprint(null);
                Resp r = Http.Send(p.BaseUrl + "/api/localsend/v2/register", "POST", MyInfoJson(false), 4000);
                Http.SetExpectedFingerprint(null);
                if (r.Ok && !string.IsNullOrEmpty(r.Body))
                {
                    Dictionary<string, object> d = Jx.Obj(Json.Parse(r.Body));
                    if (d != null)
                    {
                        Peer rp = Peer.FromJson(d, p.Ip, p.Port);
                        AddPeer(rp);
                    }
                }
            }
            catch { }
        }

        // ------------------------------------------------ 回退扫描
        static bool IsLanIp(string ip)
        {
            if (ip.StartsWith("192.168.")) return true;
            if (ip.StartsWith("10.")) return true;
            if (ip.StartsWith("172."))
            {
                int dot = ip.IndexOf('.', 4);
                if (dot > 0)
                {
                    int seg;
                    if (int.TryParse(ip.Substring(4, dot - 4), out seg) && seg >= 16 && seg <= 31) return true;
                }
            }
            return false;
        }

        List<int> ScanPorts()
        {
            List<int> ports = new List<int>();
            ports.Add(S.Port);
            if (S.Port != 53317) ports.Add(53317);
            return ports;
        }

        void MaybeScan()
        {
            if ((DateTime.Now - _lastScan).TotalSeconds < 30) return;
            List<Peer> peers = Snapshot();
            if (peers.Count > 0) return;
            _lastScan = DateTime.Now;
            List<string> hosts = new List<string>();
            foreach (string ip in LocalIp)
            {
                if (!IsLanIp(ip)) continue;
                string prefix = ip.Substring(0, ip.LastIndexOf('.') + 1);
                for (int host = 1; host < 255; host++)
                {
                    string target = prefix + host.ToString(CultureInfo.InvariantCulture);
                    hosts.Add(target);
                }
            }
            List<int> ports = ScanPorts();
            Diag.W("scan start hosts=" + hosts.Count + " ports=" + ports.Count);
            Queue<string> queue = new Queue<string>();
            foreach (string target in hosts)
            {
                foreach (int port in ports)
                {
                    string key = target + ":" + port;
                    lock (_lock)
                    {
                        if (_scanning.Contains(key)) continue;
                        _scanning.Add(key);
                    }
                    queue.Enqueue(target + "|" + port.ToString(CultureInfo.InvariantCulture) + "|" + key);
                }
            }
            object qlk = new object();
            for (int w = 0; w < 16; w++)
            {
                Thread th = new Thread(delegate ()
                {
                    while (true)
                    {
                        string job;
                        lock (qlk)
                        {
                            if (queue.Count == 0) return;
                            job = queue.Dequeue();
                        }
                        string[] parts = job.Split('|');
                        int prt;
                        if (parts.Length == 3 && int.TryParse(parts[1], out prt)) ScanHost(parts[0], prt, parts[2]);
                    }
                });
                th.IsBackground = true;
                th.Name = "scan-" + w;
                th.Start();
            }
        }

        void ScanHost(string ip, int port, string key)
        {
            try
            {
                if (Snapshot().Count > 6) return;
                string path = "/api/localsend/v2/register";
                Resp r = TryScan("https://" + ip + ":" + port + path);
                if (!r.Ok) r = TryScan("http://" + ip + ":" + port + path);
                if (!r.Ok) Diag.W("scan " + ip + ":" + port + " -> code=" + r.Code + " err=" + r.Error);
                if (r.Ok && !string.IsNullOrEmpty(r.Body))
                {
                    Dictionary<string, object> d = Jx.Obj(Json.Parse(r.Body));
                    if (d != null)
                    {
                        Peer p = Peer.FromJson(d, ip, port);
                        Diag.W("scan " + ip + ":" + port + " -> " + p.Alias + " fp=" + p.Fingerprint + " me=" + MyFingerprint);
                        if (p.Fingerprint != MyFingerprint) AddPeer(p);
                    }
                }
            }
            catch (Exception ex) { Diag.W("scan " + ip + ":" + port + " ex=" + ex.Message); }
            finally
            {
                lock (_lock) _scanning.Remove(key);
            }
        }

        Resp TryScan(string url)
        {
            Http.SetExpectedFingerprint(null);
            return Http.Send(url, "POST", MyInfoJson(false), 600);
        }

        // ------------------------------------------------ 请求处理
        void HandleRequest(HttpCtx ctx)
        {
            string path = ctx.Path.ToLowerInvariant();
            if (path == "/api/localsend/v2/info" || path == "/api/localsend/v1/info")
            {
                ctx.Respond(200, MyInfoJson(false));
                return;
            }
            if (path == "/api/localsend/v2/register")
            {
                DoRegister(ctx);
                return;
            }
            if (path == "/api/localsend/v2/prepare-upload")
            {
                DoPrepare(ctx);
                return;
            }
            if (path == "/api/localsend/v2/upload")
            {
                DoUpload(ctx);
                return;
            }
            if (path == "/api/localsend/v2/cancel")
            {
                DoCancel(ctx);
                return;
            }
            ctx.Respond(404, "{\"message\":\"not found\"}");
        }

        static string ReadAll(Stream s, int max)
        {
            StringBuilder sb = new StringBuilder();
            byte[] buf = new byte[8192];
            int total = 0;
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                total += n;
                if (total > max) break;
                sb.Append(Encoding.UTF8.GetString(buf, 0, n));
            }
            return sb.ToString();
        }

        void DoRegister(HttpCtx ctx)
        {
            string body = ReadAll(ctx.Body, 65536);
            Dictionary<string, object> d = Jx.Obj(Json.Parse(body));
            if (d != null)
            {
                Peer p = Peer.FromJson(d, ctx.RemoteIp, S.Port);
                AddPeer(p);
            }
            ctx.Respond(200, MyInfoJson(false));
        }

        void DoPrepare(HttpCtx ctx)
        {
            string body = ReadAll(ctx.Body, 4 * 1024 * 1024);
            Dictionary<string, object> root = Jx.Obj(Json.Parse(body));
            if (root == null)
            {
                ctx.Respond(400, "{}");
                return;
            }

            if (S.RequirePin && !string.IsNullOrEmpty(S.Pin))
            {
                string pin = ctx.Q("pin");
                if (pin != S.Pin)
                {
                    ctx.Respond(401, "{}");
                    return;
                }
            }

            Dictionary<string, object> info = Jx.Sub(root, "info");
            Peer from = Peer.FromJson(info, ctx.RemoteIp, S.Port);
            AddPeer(from);

            Dictionary<string, object> files = Jx.Sub(root, "files");
            if (files == null || files.Count == 0)
            {
                ctx.Respond(204, null);
                return;
            }

            InSession ses = new InSession();
            ses.Id = Util.RandHex(8);
            ses.From = from;
            foreach (KeyValuePair<string, object> kv in files)
            {
                Dictionary<string, object> fd = Jx.Obj(kv.Value);
                if (fd == null) continue;
                InFile f = new InFile();
                f.Id = string.IsNullOrEmpty(Jx.Str(fd, "id")) ? kv.Key : Jx.Str(fd, "id");
                f.Name = Jx.Str(fd, "fileName");
                f.Mime = Jx.Str(fd, "fileType");
                f.Size = Jx.Lng(fd, "size");
                f.Sha = Jx.Str(fd, "sha256");
                f.Token = Util.RandHex(8);
                if (string.IsNullOrEmpty(f.Name)) f.Name = f.Id;
                ses.Files.Add(f);
                ses.Total += f.Size;
            }
            if (ses.Files.Count == 0)
            {
                ctx.Respond(204, null);
                return;
            }

            lock (_lock) _sessions[ses.Id] = ses;

            Action<InSession> hh = Incoming;
            if (hh != null)
            {
                try { hh(ses); } catch { }
            }
            ses.Wait.WaitOne(45000);

            if (ses.Decision == 1)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("{\"sessionId\":").Append(Json.Q(ses.Id)).Append(",\"files\":{");
                for (int i = 0; i < ses.Files.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append(Json.Q(ses.Files[i].Id)).Append(":").Append(Json.Q(ses.Files[i].Token));
                }
                sb.Append("}}");
                ctx.Respond(200, sb.ToString());
            }
            else
            {
                ctx.Respond(403, "{}");
            }
        }

        void DoUpload(HttpCtx ctx)
        {
            string sid = ctx.Q("sessionId");
            string fid = ctx.Q("fileId");
            string tok = ctx.Q("token");
            if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(fid) || string.IsNullOrEmpty(tok))
            {
                ctx.Respond(400, "{}");
                return;
            }
            InSession ses = null;
            lock (_lock)
            {
                InSession s2;
                if (_sessions.TryGetValue(sid, out s2)) ses = s2;
            }
            if (ses == null || ses.Decision != 1)
            {
                ctx.Respond(403, "{}");
                return;
            }
            InFile f = null;
            foreach (InFile it in ses.Files)
            {
                if (it.Id == fid) { f = it; break; }
            }
            if (f == null || f.Token != tok)
            {
                ctx.Respond(403, "{}");
                return;
            }

            string dir = S.Destination;
            try { Directory.CreateDirectory(dir); } catch { }
            string rel = f.Name.Replace('\\', '/');
            string[] parts = rel.Split('/');
            string safeRel = string.Join("/", parts.Select(Util.SafeName).ToArray()).Trim('/');
            if (string.IsNullOrEmpty(safeRel)) safeRel = Util.SafeName(f.Name);
            string full = System.IO.Path.Combine(dir, safeRel.Replace('/', System.IO.Path.DirectorySeparatorChar));
            string subDir = System.IO.Path.GetDirectoryName(full);
            try { if (!string.IsNullOrEmpty(subDir)) Directory.CreateDirectory(subDir); } catch { }
            if (File.Exists(full)) full = Util.UniquePath(subDir, System.IO.Path.GetFileName(full));

            long got = 0;
            bool ok = true;
            System.Security.Cryptography.SHA256 sha = null;
            // 只有对方给了 sha256 且本机开启了「接收时验证校验和」，才边收边算
            if (S.VerifyChecksums && !string.IsNullOrEmpty(f.Sha)) sha = System.Security.Cryptography.SHA256.Create();
            try
            {
                using (FileStream fs = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                {
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = ctx.Body.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (ses.Cancelled) break;
                        fs.Write(buf, 0, n);
                        if (sha != null) sha.TransformBlock(buf, 0, n, null, 0);
                        got += n;
                        f.Got = got;
                        ses.Got += n;
                        ses.Touch();
                    }
                }
            }
            catch { ok = false; }

            bool badSum = false;
            if (sha != null)
            {
                try
                {
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    string hex = BitConverter.ToString(sha.Hash).Replace("-", "");
                    if (!string.Equals(hex, f.Sha, StringComparison.OrdinalIgnoreCase)) { ok = false; badSum = true; }
                }
                catch { }
                try { sha.Dispose(); } catch { }
            }

            if (!ok || ses.Cancelled)
            {
                try { File.Delete(full); } catch { }
                if (badSum)
                {
                    Action<string> tt = Toast;
                    if (tt != null) { try { tt("「" + f.Name + "」校验和不匹配，已丢文件"); } catch { } }
                }
                ctx.Respond(ses.Cancelled ? 409 : 422, "{}");
                return;
            }
            f.Saved = full;
            f.Got = got;
            ctx.Respond(200, null);

            bool allDone = true;
            foreach (InFile it in ses.Files) { if (string.IsNullOrEmpty(it.Saved)) { allDone = false; break; } }
            if (allDone && !ses.DoneNotified)
            {
                ses.DoneNotified = true;
                Action<InSession> h2 = ReceiveDone;
                if (h2 != null) { try { h2(ses); } catch { } }
            }
        }

        void DoCancel(HttpCtx ctx)
        {
            string sid = ctx.Q("sessionId");
            InSession ses = null;
            lock (_lock) { if (sid != null) _sessions.TryGetValue(sid, out ses); }
            if (ses != null)
            {
                ses.Cancelled = true;
                ses.Wait.Set();
                Action<InSession> h = ReceiveDone;
                if (h != null) { try { h(ses); } catch { } }
            }
            ctx.Respond(200, null);
        }

        void CleanSessions()
        {
            List<InSession> done = new List<InSession>();
            lock (_lock)
            {
                List<string> old = new List<string>();
                foreach (KeyValuePair<string, InSession> kv in _sessions)
                {
                    if ((DateTime.Now - kv.Value.Created).TotalMinutes > 5) old.Add(kv.Key);
                }
                foreach (string k in old) _sessions.Remove(k);
            }
        }

        public string IncomingSummary(InSession ses)
        {
            return ses.Files.Count.ToString(CultureInfo.InvariantCulture) + " 个文件 · " + Util.Human(ses.Total);
        }

        // ------------------------------------------------ 发送
        public void SendTo(List<Peer> targets, List<SendItem> items)
        {
            foreach (Peer p in targets)
            {
                OutTransfer t = new OutTransfer();
                t.Target = p;
                t.Items = items;
                Action<OutTransfer> h = TransferStarted;
                if (h != null) h(t);
                Thread th = new Thread(delegate () { RunSend(t); });
                th.IsBackground = true;
                th.Name = "send-" + p.Alias;
                th.Start();
            }
        }

        void RunSend(OutTransfer t)
        {
            try
            {
                long total = 0;
                foreach (SendItem it in t.Items) total += it.Size;
                t.SetTotal(total);

                // 开了「发送时创建校验和」：先把每个文件的 SHA-256 算出来，随后写进 prepare-upload
                string[] shas = null;
                if (S.CreateChecksums && t.Items.Count > 0)
                {
                    shas = new string[t.Items.Count];
                    t.SetStatus("正在计算校验和…");
                    for (int i = 0; i < t.Items.Count; i++)
                    {
                        if (t.Cancelled) break;
                        try { shas[i] = Util.FileSha256Hex(t.Items[i].Path); } catch { shas[i] = null; }
                    }
                }

                StringBuilder files = new StringBuilder();
                for (int i = 0; i < t.Items.Count; i++)
                {
                    SendItem it = t.Items[i];
                    if (i > 0) files.Append(",");
                    files.Append(Json.Q("f" + i)).Append(":{");
                    files.Append(Json.P("id", "f" + i)).Append(",");
                    files.Append(Json.P("fileName", it.Name)).Append(",");
                    files.Append(Json.P("size", it.Size)).Append(",");
                    files.Append(Json.P("fileType", it.Mime));
                    if (shas != null && !string.IsNullOrEmpty(shas[i])) files.Append(",").Append(Json.P("sha256", shas[i]));
                    files.Append("}");
                }
                string prepBody = "{\"info\":" + MyInfoJson(false) + ",\"files\":{" + files + "}}";

                string sessionId = null;
                Dictionary<string, string> tokens = new Dictionary<string, string>();
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    string url = t.Target.BaseUrl + "/api/localsend/v2/prepare-upload";
                    if (!string.IsNullOrEmpty(t.Pin)) url += "?pin=" + Uri.EscapeDataString(t.Pin);
                    if (t.Target.Protocol == "https") Http.SetExpectedFingerprint(t.Target.Fingerprint);
                    else Http.SetExpectedFingerprint(null);
                    t.SetStatus("正在请求对方接收…");
                    Resp r = Http.Send(url, "POST", prepBody, 16000);
                    Http.SetExpectedFingerprint(null);

                    if (r.Code == 401)
                    {
                        string pin = null;
                        Func<OutTransfer, string> hh = PinProvider;
                        if (hh != null) pin = hh(t);
                        if (string.IsNullOrEmpty(pin))
                        {
                            t.SetStatus("对方需要 PIN，已取消");
                            Finish(t, false, "需要 PIN");
                            return;
                        }
                        t.Pin = pin;
                        continue;
                    }
                    if (r.Code == 403)
                    {
                        t.SetStatus("对方拒绝接收");
                        Finish(t, false, "对方拒绝");
                        return;
                    }
                    if (r.Code == 409)
                    {
                        t.SetStatus("对方正忙，稍后再试");
                        Finish(t, false, "对方正忙");
                        return;
                    }
                    if (r.Code == 204)
                    {
                        t.Complete("对方已接收（无需传输）");
                        Finish(t, true, "");
                        return;
                    }
                    if (!r.Ok || string.IsNullOrEmpty(r.Body))
                    {
                        t.SetStatus(r.Code == 0 ? "连接失败：" + r.Error : "请求失败 (" + r.Code + ")");
                        Finish(t, false, "连接失败");
                        return;
                    }

                    Dictionary<string, object> d = Jx.Obj(Json.Parse(r.Body));
                    sessionId = Jx.Str(d, "sessionId");
                    Dictionary<string, object> tf = Jx.Sub(d, "files");
                    if (tf != null)
                    {
                        foreach (KeyValuePair<string, object> kv in tf)
                        {
                            tokens[kv.Key] = Jx.Str(tf, kv.Key);
                        }
                    }
                    break;
                }

                if (string.IsNullOrEmpty(sessionId))
                {
                    t.SetStatus("未能建立会话");
                    Finish(t, false, "未能建立会话");
                    return;
                }

                for (int i = 0; i < t.Items.Count; i++)
                {
                    if (t.Cancelled)
                    {
                        try
                        {
                            Http.Send(t.Target.BaseUrl + "/api/localsend/v2/cancel?sessionId=" + Uri.EscapeDataString(sessionId), "POST", "", 4000);
                        }
                        catch { }
                        t.SetStatus("已取消");
                        Finish(t, false, "已取消");
                        return;
                    }
                    SendItem it = t.Items[i];
                    string fileId = "f" + i;
                    string token;
                    if (!tokens.TryGetValue(fileId, out token) || string.IsNullOrEmpty(token)) continue;
                    string url = t.Target.BaseUrl + "/api/localsend/v2/upload?sessionId=" + Uri.EscapeDataString(sessionId)
                        + "&fileId=" + Uri.EscapeDataString(fileId) + "&token=" + Uri.EscapeDataString(token);
                    if (t.Target.Protocol == "https") Http.SetExpectedFingerprint(t.Target.Fingerprint);
                    else Http.SetExpectedFingerprint(null);
                    long before = 0;
                    Resp up = Http.UploadFile(url, it.Path, it.Size, delegate (long sent)
                    {
                        long delta = sent - before;
                        before = sent;
                        if (delta > 0) t.AddProgress(delta);
                    });
                    Http.SetExpectedFingerprint(null);
                    if (!up.Ok)
                    {
                        t.SetStatus(up.Code == 0 ? "传输中断：" + up.Error : "传输失败 (" + up.Code + ")");
                        Finish(t, false, "传输失败");
                        return;
                    }
                }

                t.Complete("已发送");
                Finish(t, true, "");
            }
            catch (Exception ex)
            {
                t.SetStatus("出错：" + ex.Message);
                Finish(t, false, ex.Message);
            }
        }

        void Finish(OutTransfer t, bool ok, string err)
        {
            Action<OutTransfer> h = TransferDone;
            if (h != null) { try { h(t); } catch { } }
        }

        public void AddHistory(Hist h)
        {
            S.History.Add(h);
            if (S.History.Count > 300) S.History.RemoveRange(0, S.History.Count - 300);
            S.Save();
        }

        public bool IsFavorite(string key) { return S.Favorites.Contains(key); }

        public void AddPeerExternal(Peer p) { AddPeer(p); }

        public void ToggleFavorite(string key)
        {
            if (S.Favorites.Contains(key)) S.Favorites.Remove(key);
            else S.Favorites.Add(key);
            S.Save();
        }
    }
}



