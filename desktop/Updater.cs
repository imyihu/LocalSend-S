using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace LSApple
{
    class UpdateInfo
    {
        public string Tag = "";
        public string Version = "";
        public string Notes = "";
        public string ZipUrl = "";
        public long ZipSize;
    }

    // 自动检查更新：读 GitHub 最新发行版 -> 弹窗展示更新内容 -> 下载便携包 -> 解压覆盖程序目录
    // -> 用户点「重启更新」后写一个替换脚本，退出本进程、换掉 exe、再拉起新版
    static class Updater
    {
        public const string Repo = "imyihu/localsend-simple";
        const string ApiUrl = "https://api.github.com/repos/imyihu/localsend-simple/releases/latest";

        public static bool Busy;

        static void Tls()
        {
            try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11; } catch { }
        }

        public static string ExePath
        {
            get
            {
                try { return Process.GetCurrentProcess().MainModule.FileName; }
                catch { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LocalSend S.exe"); }
            }
        }

        public static string AppDir
        {
            get { return Path.GetDirectoryName(ExePath); }
        }

        // "1.0.7" / "v1.0.7" / "1.0.7-beta" -> 数字段
        static int[] Parts(string v)
        {
            if (v == null) return new int[] { 0 };
            v = v.Trim().TrimStart('v', 'V');
            int cut = v.IndexOfAny(new char[] { '-', '+', ' ' });
            if (cut > 0) v = v.Substring(0, cut);
            string[] raw = v.Split('.');
            int[] r = new int[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                int n = 0;
                int.TryParse(raw[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                r[i] = n;
            }
            return r;
        }

        public static int Compare(string a, string b)
        {
            int[] x = Parts(a), y = Parts(b);
            int len = Math.Max(x.Length, y.Length);
            for (int i = 0; i < len; i++)
            {
                int p = i < x.Length ? x[i] : 0;
                int q = i < y.Length ? y[i] : 0;
                if (p != q) return p < q ? -1 : 1;
            }
            return 0;
        }

        public static UpdateInfo Check()
        {
            Tls();
            UpdateInfo info = new UpdateInfo();
            string json;
            using (WebClient wc = new WebClient())
            {
                wc.Headers["User-Agent"] = "LocalSendS-Updater";
                wc.Headers["Accept"] = "application/vnd.github+json";
                wc.Encoding = Encoding.UTF8;
                json = wc.DownloadString(ApiUrl);
            }
            Dictionary<string, object> d = Jx.Obj(Json.Parse(json));
            if (d == null) return null;
            info.Tag = Jx.Str(d, "tag_name");
            info.Version = info.Tag.TrimStart('v', 'V');
            info.Notes = Jx.Str(d, "body");
            object assetsObj = d.ContainsKey("assets") ? d["assets"] : null;
            List<object> assets = Jx.Arr(assetsObj);
            if (assets != null)
            {
                foreach (object o in assets)
                {
                    Dictionary<string, object> a = Jx.Obj(o);
                    if (a == null) continue;
                    string name = Jx.Str(a, "name");
                    if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                    info.ZipUrl = Jx.Str(a, "browser_download_url");
                    info.ZipSize = Jx.Lng(a, "size");
                    break;
                }
            }
            if (string.IsNullOrEmpty(info.Version)) return null;
            return info;
        }

        // 下载 + 解压到临时目录，返回该目录（失败返回 null，err 里给原因）
        public static string Download(string info_zipUrl, long size, Action<string> say, out string err)
        {
            err = "";
            string tmp = Path.Combine(Path.GetTempPath(), "LocalSendS-update-" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture));
            string zip = Path.Combine(tmp, "update.zip");
            string dir = Path.Combine(tmp, "files");
            try
            {
                Directory.CreateDirectory(tmp);
                Tls();
                using (WebClient wc = new WebClient())
                {
                    wc.Headers["User-Agent"] = "LocalSendS-Updater";
                    wc.DownloadProgressChanged += delegate (object s, DownloadProgressChangedEventArgs e)
                    {
                        if (say != null)
                        {
                            if (e.TotalBytesToReceive > 0)
                                say(string.Format(CultureInfo.InvariantCulture, "正在下载 {0:0}%", e.ProgressPercentage));
                            else say("正在下载…");
                        }
                    };
                    wc.DownloadFile(info_zipUrl, zip);
                }
                if (say != null) say("正在解压…");
                Directory.CreateDirectory(dir);
                ZipFile.ExtractToDirectory(zip, dir);
                try { File.Delete(zip); } catch { }
                return dir;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return null;
            }
        }

        // 把解压出来的文件覆盖到程序目录；正在运行的 exe 留到退出后由脚本替换
        public static int Stage(string stagingDir, out string exeStaged)
        {
            exeStaged = "";
            int copied = 0;
            string self = ExePath;
            string selfDir = AppDir;
            string[] files = Directory.GetFiles(stagingDir, "*", SearchOption.AllDirectories);
            foreach (string f in files)
            {
                string rel = f.Substring(stagingDir.TrimEnd('\\', '/').Length).TrimStart('\\', '/');
                string target = Path.Combine(selfDir, rel);
                try
                {
                    if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(Path.GetFullPath(target), Path.GetFullPath(self), StringComparison.OrdinalIgnoreCase))
                    {
                        exeStaged = f;   // 正在运行，复制会失败，留给脚本
                        continue;
                    }
                    string parent = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
                    File.Copy(f, target, true);
                    copied++;
                }
                catch { }
            }
            return copied;
        }

        // 写替换脚本：等本进程退出 -> 覆盖 exe -> 拉起新版 -> 删脚本
        public static void Restart(string stagedExe)
        {
            string self = ExePath;
            string dir = AppDir;
            string bat = Path.Combine(Path.GetTempPath(), "localsend-s-update-" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture) + ".bat");
            int pid = 0;
            try { pid = Process.GetCurrentProcess().Id; } catch { }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine(":wait");
            sb.AppendLine("timeout /t 1 /nobreak >nul");
            sb.AppendLine("tasklist /fi \"PID eq " + pid.ToString(CultureInfo.InvariantCulture) + "\" | find \"" + pid.ToString(CultureInfo.InvariantCulture) + "\" >nul && goto wait");
            sb.AppendLine("copy /y \"" + stagedExe + "\" \"" + self + "\" >nul");
            sb.AppendLine("start \"\" \"" + self + "\"");
            sb.AppendLine("del \"%~f0\"");
            try
            {
                File.WriteAllText(bat, sb.ToString(), new UTF8Encoding(false));
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"");
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.WorkingDirectory = dir;
                Process.Start(psi);
            }
            catch { }
        }

        // GitHub 的 markdown 更新说明 -> 界面里能直接显示的纯文本
        public static string Plain(string md)
        {
            if (string.IsNullOrEmpty(md)) return "";
            StringBuilder sb = new StringBuilder();
            foreach (string rawLine in md.Replace("\r\n", "\n").Split('\n'))
            {
                string l = rawLine.TrimEnd();
                if (l.StartsWith("|"))
                {
                    string cell = l.Trim('|').Replace("|", "  ").Replace("---", "").Trim();
                    if (cell.Length > 0) { sb.Append("  ").Append(cell).Append('\n'); }
                    continue;
                }
                if (l.StartsWith("```")) continue;
                string t = l.TrimStart();
                bool bullet = t.StartsWith("- ") || t.StartsWith("* ");
                if (bullet) t = "· " + t.Substring(2);
                else if (t.StartsWith("### ")) t = t.Substring(4);
                else if (t.StartsWith("## ")) t = t.Substring(3);
                else if (t.StartsWith("# ")) t = t.Substring(2);
                t = t.Replace("**", "").Replace("__", "").Replace("`", "");
                // 链接 [文字](url) -> 文字
                int guard = 0;
                while (guard++ < 200)
                {
                    int a = t.IndexOf('[');
                    if (a < 0) break;
                    int b = t.IndexOf("](", a);
                    if (b < 0) break;
                    int c = t.IndexOf(')', b);
                    if (c < 0) break;
                    t = t.Substring(0, a) + t.Substring(a + 1, b - a - 1) + t.Substring(c + 1);
                }
                if (l != l.TrimStart()) t = "  " + t;
                sb.Append(t).Append('\n');
            }
            return sb.ToString().Trim();
        }
    }

    // 发现新版本的弹窗：标题 + 更新内容 + 确认更新 / 下次提醒 / 不再提醒
    class UpdateWindow : Window
    {
        readonly TextBlock _status;
        readonly Button _btnOk, _btnLater, _btnNever;
        readonly Settings _settings;
        readonly Action<string> _toast;
        UpdateInfo _info;
        string _stagedExe;
        bool _downloaded;

        static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(29, 29, 31));
        static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(161, 161, 166));
        static readonly Brush Line = new SolidColorBrush(Color.FromRgb(239, 239, 242));
        static readonly Brush CardBk = Brushes.White;
        static readonly Brush Bk = new SolidColorBrush(Color.FromRgb(245, 245, 247));
        static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0, 122, 255));

        public UpdateWindow(Window owner, Settings s, UpdateInfo info, Action<string> toast)
        {
            _settings = s;
            _toast = toast;
            _info = info;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 560;
            Height = 520;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            if (owner != null) Owner = owner;
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            UseLayoutRounding = true;

            Border shell = new Border();
            shell.Background = Bk;
            shell.CornerRadius = new CornerRadius(16);
            shell.BorderBrush = new SolidColorBrush(Color.FromRgb(228, 228, 233));
            shell.BorderThickness = new Thickness(1);
            shell.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 26, ShadowDepth = 4, Opacity = 0.16, Color = Colors.Black };
            Content = shell;

            Grid root = new Grid();
            root.Margin = new Thickness(24, 22, 24, 20);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            shell.Child = root;

            StackPanel head = new StackPanel();
            head.Children.Add(Text("发现新版本 " + info.Version, 19, FontWeights.SemiBold, Ink));
            head.Children.Add(Text("当前版本 " + Controller.AppVersion + " · 新版本会覆盖到本目录，重启程序即生效", 11.5, FontWeights.Normal, Dim, new Thickness(0, 5, 0, 0)));
            root.Children.Add(head);

            Border box = new Border();
            box.Background = CardBk;
            box.CornerRadius = new CornerRadius(12);
            box.BorderBrush = Line;
            box.BorderThickness = new Thickness(1);
            box.Margin = new Thickness(0, 16, 0, 0);
            box.Padding = new Thickness(16, 14, 16, 14);
            Grid.SetRow(box, 2);
            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            TextBlock body = Text(Updater.Plain(info.Notes), 12.5, FontWeights.Normal, Ink);
            body.TextWrapping = TextWrapping.Wrap;
            body.LineHeight = 21;
            sv.Content = body;
            box.Child = sv;
            root.Children.Add(box);

            _status = Text("", 11, FontWeights.Normal, Dim);
            _status.Margin = new Thickness(2, 12, 0, 0);
            Grid.SetRow(_status, 3);
            root.Children.Add(_status);

            Grid bar = new Grid();
            bar.Margin = new Thickness(0, 14, 0, 0);
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(bar, 4);
            root.Children.Add(bar);

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal };
            _btnNever = Ghost("不再提醒");
            _btnLater = Ghost("下次提醒");
            _btnNever.Margin = new Thickness(0, 0, 8, 0);
            _btnLater.Margin = new Thickness(0, 0, 8, 0);
            left.Children.Add(_btnNever);
            left.Children.Add(_btnLater);
            bar.Children.Add(left);

            _btnOk = Primary("确认更新");
            Grid.SetColumn(_btnOk, 1);
            bar.Children.Add(_btnOk);

            _btnNever.Click += delegate
            {
                _settings.SkipVersion = _info.Version;
                _settings.Save();
                if (_toast != null) _toast("已忽略 " + _info.Version + "，可在设置里重新开启自动检查");
                Close();
            };
            _btnLater.Click += delegate { Close(); };
            _btnOk.Click += delegate { OnOk(); };

            if (string.IsNullOrEmpty(Updater.Plain(info.Notes)))
                body.Text = "（本次发行版没有写更新说明）";
        }

        TextBlock Text(string s, double size, FontWeight weight, Brush brush, Thickness? margin = null)
        {
            TextBlock t = new TextBlock();
            t.Text = s;
            t.FontSize = size;
            t.FontWeight = weight;
            t.Foreground = brush;
            t.TextWrapping = TextWrapping.Wrap;
            if (margin.HasValue) t.Margin = margin.Value;
            return t;
        }

        Button Ghost(string text)
        {
            Button b = new Button();
            b.Content = text;
            b.FontSize = 12.5;
            b.Foreground = Dim;
            b.Background = Brushes.Transparent;
            b.BorderThickness = new Thickness(0);
            b.Padding = new Thickness(10, 7, 10, 7);
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Template = FlatTemplate(Brushes.Transparent, Dim);
            b.MouseEnter += delegate { b.Foreground = Ink; };
            b.MouseLeave += delegate { b.Foreground = Dim; };
            return b;
        }

        Button Primary(string text)
        {
            Button b = new Button();
            b.Content = text;
            b.FontSize = 13;
            b.FontWeight = FontWeights.SemiBold;
            b.Foreground = Brushes.White;
            b.Background = Accent;
            b.BorderThickness = new Thickness(0);
            b.Padding = new Thickness(20, 9, 20, 9);
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.Template = FlatTemplate(Accent, Brushes.White);
            return b;
        }

        ControlTemplate FlatTemplate(Brush bk, Brush fg)
        {
            ControlTemplate t = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, bk);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            border.SetValue(Border.PaddingProperty, new Thickness(2));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            t.VisualTree = border;
            return t;
        }

        void OnOk()
        {
            if (Updater.Busy) return;
            if (_downloaded)
            {
                // 第二次点击：关掉自己，让脚本换 exe 并拉起新版
                Updater.Restart(_stagedExe);
                _settings.Save();
                Application.Current.Shutdown();
                return;
            }
            if (string.IsNullOrEmpty(_info.ZipUrl))
            {
                _status.Text = "这个发行版没有可下载的 Windows 包";
                return;
            }
            Updater.Busy = true;
            _btnOk.IsEnabled = false;
            _btnLater.IsEnabled = false;
            _btnNever.IsEnabled = false;
            _btnOk.Content = "正在更新…";

            Thread th = new Thread(delegate ()
            {
                string err;
                string dir = Updater.Download(_info.ZipUrl, _info.ZipSize, delegate (string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { _status.Text = msg; }));
                }, out err);
                if (dir == null)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        Updater.Busy = false;
                        _btnOk.IsEnabled = true; _btnLater.IsEnabled = true; _btnNever.IsEnabled = true;
                        _btnOk.Content = "重试";
                        _status.Text = "更新失败：" + err;
                    }));
                    return;
                }
                string stagedExe;
                int copied = Updater.Stage(dir, out stagedExe);
                _stagedExe = stagedExe;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    Updater.Busy = false;
                    _btnLater.IsEnabled = true;
                    _btnNever.IsEnabled = true;
                    _btnOk.IsEnabled = true;
                    if (copied == 0 && string.IsNullOrEmpty(stagedExe))
                    {
                        _btnOk.Content = "重试";
                        _status.Text = "文件替换失败，请检查程序目录的写权限";
                        return;
                    }
                    _downloaded = !string.IsNullOrEmpty(stagedExe);
                    if (_downloaded)
                    {
                        _btnOk.Content = "重启更新";
                        _status.Text = "已更新到 " + _info.Version + "，点「重启更新」后自动重启";
                    }
                    else
                    {
                        _btnOk.Content = "完成";
                        _status.Text = "已更新到 " + _info.Version + "（主程序无法覆盖，重启程序后生效）";
                    }
                }));
            });
            th.IsBackground = true;
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
        }
    }
}
