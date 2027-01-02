using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace LSApple
{
    // ============================================================ JSON
    static class Json
    {
        public static string Esc(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        public static string Q(string s) { return "\"" + Esc(s) + "\""; }
        public static string P(string k, string v) { return Q(k) + ":" + Q(v); }
        public static string P(string k, long v) { return Q(k) + ":" + v.ToString(CultureInfo.InvariantCulture); }
        public static string P(string k, bool v) { return Q(k) + ":" + (v ? "true" : "false"); }

        public static object Parse(string text)
        {
            JsonParser p = new JsonParser(text);
            return p.Value();
        }
    }

    class JsonParser
    {
        readonly string s;
        int i;

        public JsonParser(string text) { s = text ?? ""; i = 0; }

        void Ws()
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') i++;
                else break;
            }
        }

        public object Value()
        {
            Ws();
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return Obj();
            if (c == '[') return Arr();
            if (c == '"') return Str();
            if (c == 't') { i += 4; return true; }
            if (c == 'f') { i += 5; return false; }
            if (c == 'n') { i += 4; return null; }
            return Num();
        }

        Dictionary<string, object> Obj()
        {
            Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.Ordinal);
            i++; // {
            while (true)
            {
                Ws();
                if (i >= s.Length) break;
                if (s[i] == '}') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                if (s[i] != '"') { i++; continue; }
                string k = Str();
                Ws();
                if (i < s.Length && s[i] == ':') i++;
                object v = Value();
                d[k] = v;
            }
            return d;
        }

        List<object> Arr()
        {
            List<object> list = new List<object>();
            i++; // [
            while (true)
            {
                Ws();
                if (i >= s.Length) break;
                if (s[i] == ']') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                list.Add(Value());
            }
            return list;
        }

        string Str()
        {
            StringBuilder sb = new StringBuilder();
            i++; // "
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 <= s.Length)
                            {
                                int code;
                                if (int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        double Num()
        {
            int start = i;
            while (i < s.Length)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') i++;
                else break;
            }
            double d;
            double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
            return d;
        }
    }

    static class Jx
    {
        public static Dictionary<string, object> Obj(object o)
        {
            return o as Dictionary<string, object>;
        }

        public static List<object> Arr(object o)
        {
            return o as List<object>;
        }

        public static string Str(Dictionary<string, object> d, string k)
        {
            if (d == null) return "";
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return "";
            string s = o as string;
            if (s != null) return s;
            if (o is bool) return ((bool)o) ? "true" : "false";
            if (o is double) return ((double)o).ToString(CultureInfo.InvariantCulture);
            return o.ToString();
        }

        public static long Lng(Dictionary<string, object> d, string k)
        {
            if (d == null) return 0;
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return 0;
            if (o is double) return (long)(double)o;
            long v;
            long.TryParse(o.ToString(), out v);
            return v;
        }

        public static bool Bool(Dictionary<string, object> d, string k)
        {
            if (d == null) return false;
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return false;
            if (o is bool) return (bool)o;
            return string.Equals(o.ToString(), "true", StringComparison.OrdinalIgnoreCase);
        }

        public static Dictionary<string, object> Sub(Dictionary<string, object> d, string k)
        {
            if (d == null) return null;
            object o;
            if (!d.TryGetValue(k, out o)) return null;
            return o as Dictionary<string, object>;
        }
    }

    // ============================================================ 通用工具
    static class Util
    {
        public static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("X2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        // 整文件 SHA-256（大写十六进制，与 LocalSend 协议里的 sha256 字段一致）
        public static string FileSha256Hex(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        public static string RandHex(int bytes)
        {
            byte[] b = new byte[bytes];
            using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b);
            StringBuilder sb = new StringBuilder(bytes * 2);
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static string Human(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double v = bytes / 1024.0;
            if (v < 1024) return v.ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            v /= 1024.0;
            if (v < 1024) return v.ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            v /= 1024.0;
            return v.ToString("0.##", CultureInfo.InvariantCulture) + " GB";
        }

        public static string MimeOf(string name)
        {
            string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
            switch (ext)
            {
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".png": return "image/png";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".heic": return "image/heic";
                case ".bmp": return "image/bmp";
                case ".mp4": return "video/mp4";
                case ".mov": return "video/quicktime";
                case ".mkv": return "video/x-matroska";
                case ".avi": return "video/x-msvideo";
                case ".mp3": return "audio/mpeg";
                case ".m4a": return "audio/mp4";
                case ".wav": return "audio/wav";
                case ".flac": return "audio/flac";
                case ".pdf": return "application/pdf";
                case ".zip": return "application/zip";
                case ".rar": return "application/vnd.rar";
                case ".7z": return "application/x-7z-compressed";
                case ".apk": case ".apks": return "application/vnd.android.package-archive";
                case ".exe": case ".msi": return "application/vnd.microsoft.portable-executable";
                case ".txt": case ".log": case ".md": return "text/plain";
                case ".json": return "application/json";
                case ".doc": case ".docx": return "application/msword";
                case ".xls": case ".xlsx": return "application/vnd.ms-excel";
                case ".ppt": case ".pptx": return "application/vnd.ms-powerpoint";
                default: return "application/octet-stream";
            }
        }

        public static readonly string[] ImageExt = { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".heic", ".heif", ".tif", ".tiff" };
        public static readonly string[] VideoExt = { ".mp4", ".mov", ".mkv", ".avi", ".wmv", ".flv", ".webm", ".m4v" };
        public static readonly string[] AudioExt = { ".mp3", ".m4a", ".wav", ".flac", ".aac", ".ogg", ".wma" };

        public static string GlyphFor(string name, bool isDir)
        {
            if (isDir) return "\uE8B7";
            string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
            if (ImageExt.Contains(ext)) return "\uEB9F";
            if (VideoExt.Contains(ext)) return "\uE714";
            if (AudioExt.Contains(ext)) return "\uE8D6";
            if (ext == ".pdf") return "\uEA90";
            if (ext == ".zip" || ext == ".rar" || ext == ".7z") return "\uF012";
            if (ext == ".txt" || ext == ".log" || ext == ".md") return "\uE8A5";
            return "\uE8A5";
        }

        public static string SafeName(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (c < 32) continue;
                if ("<>:\"/\\|?*".IndexOf(c) >= 0) continue;
                sb.Append(c);
            }
            string s = sb.ToString().TrimEnd(' ', '.');
            if (s.Length == 0) s = "file";
            return s;
        }

        public static string UniquePath(string dir, string fileName)
        {
            string full = Path.Combine(dir, fileName);
            if (!File.Exists(full) && !Directory.Exists(full)) return full;
            string baseName = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            for (int i = 1; i < 10000; i++)
            {
                string p = Path.Combine(dir, baseName + " (" + i + ")" + ext);
                if (!File.Exists(p) && !Directory.Exists(p)) return p;
            }
            return Path.Combine(dir, Guid.NewGuid().ToString("N") + ext);
        }
    }

    // ============================================================ 设备
    class Peer
    {
        public string Alias = "";
        public string Version = "";
        public string DeviceModel = "";
        public string DeviceType = "desktop";
        public string Fingerprint = "";
        public string Protocol = "http";
        public string Ip = "";
        public int Port = 53317;
        public bool Download;
        public DateTime Seen = DateTime.Now;

        public string Key
        {
            get { return string.IsNullOrEmpty(Fingerprint) ? Ip + ":" + Port : Fingerprint; }
        }

        public string BaseUrl
        {
            get { return (Protocol == "https" ? "https://" : "http://") + Ip + ":" + Port; }
        }

        public string TypeName
        {
            get
            {
                switch (DeviceType)
                {
                    case "mobile": return "手机";
                    case "web": return "浏览器";
                    case "headless": return "终端";
                    case "server": return "服务器";
                    default: return "电脑";
                }
            }
        }

        public string Glyph
        {
            get
            {
                switch (DeviceType)
                {
                    case "mobile": return "\uE8EA";
                    case "web": return "\uE774";
                    case "server": return "\uE968";
                    default: return "\uE7F4";
                }
            }
        }

        public static Peer FromJson(Dictionary<string, object> d, string ip, int fallbackPort)
        {
            Peer p = new Peer();
            p.Alias = Jx.Str(d, "alias");
            p.Version = Jx.Str(d, "version");
            p.DeviceModel = Jx.Str(d, "deviceModel");
            p.DeviceType = Jx.Str(d, "deviceType");
            if (string.IsNullOrEmpty(p.DeviceType)) p.DeviceType = "desktop";
            p.Fingerprint = Jx.Str(d, "fingerprint");
            p.Protocol = Jx.Str(d, "protocol");
            if (string.IsNullOrEmpty(p.Protocol)) p.Protocol = "https";
            p.Download = Jx.Bool(d, "download");
            long port = Jx.Lng(d, "port");
            p.Port = port > 0 && port < 65536 ? (int)port : fallbackPort;
            if (!string.IsNullOrEmpty(ip)) p.Ip = ip;
            p.Seen = DateTime.Now;
            return p;
        }

        public string ToJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append(Json.P("alias", Alias)).Append(",");
            sb.Append(Json.P("version", Version)).Append(",");
            sb.Append(Json.P("deviceModel", DeviceModel)).Append(",");
            sb.Append(Json.P("deviceType", DeviceType)).Append(",");
            sb.Append(Json.P("fingerprint", Fingerprint)).Append(",");
            sb.Append(Json.P("port", Port)).Append(",");
            sb.Append(Json.P("protocol", Protocol)).Append(",");
            sb.Append("\"download\":false");
            sb.Append("}");
            return sb.ToString();
        }
    }

    // ============================================================ HTTP 客户端
    class Resp
    {
        public int Code;
        public string Body = "";
        public string Error = "";
        public bool Ok { get { return Code >= 200 && Code < 300; } }
    }

    // ============================================================ 迷你 HTTP 服务端
    class HttpCtx
    {
        public string Method = "";
        public string Path = "";
        public string RemoteIp = "";
        public Dictionary<string, string> Query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Stream Body;
        public long ContentLength;
        public bool Handled;
        public int Status = 200;
        public string Json = null;

        public string Q(string k)
        {
            string v;
            return Query.TryGetValue(k, out v) ? v : null;
        }

        public void Respond(int code, string json)
        {
            Status = code;
            Json = json;
            Handled = true;
        }
    }

    class PrefixStream : Stream
    {
        readonly int first;
        readonly bool has;
        readonly Stream inner;

        public PrefixStream(int firstByte, Stream inner)
        {
            first = firstByte;
            has = true;
            this.inner = inner;
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return true; } }
        public override long Length { get { return 0; } }
        public override long Position { get { return 0; } set { } }
        public override void Flush() { inner.Flush(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (has)
            {
                if (count <= 0) return 0;
                buffer[offset] = (byte)first;
                return 1;
            }
            return inner.Read(buffer, offset, count);
        }

        public override int ReadByte()
        {
            if (has) return first;
            return inner.ReadByte();
        }

        public override void Write(byte[] buffer, int offset, int count) { inner.Write(buffer, offset, count); }
        public override long Seek(long offset, SeekOrigin origin) { return 0; }
        public override void SetLength(long value) { }
    }

    class BodyStream : Stream
    {
        readonly Stream inner;
        long remaining;

        public BodyStream(Stream inner, long length)
        {
            this.inner = inner;
            remaining = length;
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { return 0; } }
        public override long Position { get { return 0; } set { } }
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (remaining <= 0) return 0;
            int want = (int)Math.Min(count, remaining);
            int n = inner.Read(buffer, offset, want);
            if (n > 0) remaining -= n;
            return n;
        }

        public override int ReadByte()
        {
            byte[] one = new byte[1];
            int n = Read(one, 0, 1);
            return n == 1 ? one[0] : -1;
        }

        public override long Seek(long offset, SeekOrigin origin) { return 0; }
        public override void SetLength(long value) { }
        public override void Write(byte[] buffer, int offset, int count) { }
    }

    class MiniHttpServer
    {
        readonly object _sync = new object();
        TcpListener _listener;
        volatile bool _running;
        X509Certificate2 _cert;
        public Action<HttpCtx> Handler;
        public int Port;

        public bool Running { get { return _running; } }

        public X509Certificate2 Cert { get { return _cert; } }

        public void Start(int port, X509Certificate2 cert)
        {
            Stop();
            _cert = cert;
            Port = port;
            TcpListener l = new TcpListener(IPAddress.Any, port);
            l.Start();
            _listener = l;
            _running = true;
            Thread t = new Thread(AcceptLoop);
            t.IsBackground = true;
            t.Name = "http-accept";
            t.Start();
        }

        public void Stop()
        {
            _running = false;
            try
            {
                if (_listener != null) _listener.Stop();
            }
            catch { }
            _listener = null;
        }

        void AcceptLoop()
        {
            while (_running)
            {
                TcpClient c = null;
                try { c = _listener.AcceptTcpClient(); }
                catch { if (!_running) break; Thread.Sleep(30); continue; }
                TcpClient client = c;
                ThreadPool.QueueUserWorkItem(delegate { Serve(client); });
            }
        }

        void Serve(TcpClient client)
        {
            Stream net = null;
            try
            {
                client.NoDelay = true;
                net = client.GetStream();
                net.ReadTimeout = 120000;
                net.WriteTimeout = 120000;
                int first = -1;
                try
                {
                    byte[] peek = new byte[1];
                    int got = client.Client.Receive(peek, 1, SocketFlags.Peek);
                    if (got <= 0) return;
                    first = peek[0];
                }
                catch { return; }
                Stream s = net;
                if (first == 0x16)
                {
                    SslStream ssl = new SslStream(net, false);
                    ssl.AuthenticateAsServer(_cert, false, SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls, false);
                    ssl.ReadTimeout = 120000;
                    ssl.WriteTimeout = 120000;
                    s = ssl;
                }

                string requestLine = ReadLine(s);
                if (requestLine == null || requestLine.Length == 0) return;
                string[] parts = requestLine.Split(' ');
                if (parts.Length < 2) return;

                HttpCtx ctx = new HttpCtx();
                ctx.Method = parts[0].ToUpperInvariant();
                string target = parts[1];
                int qIdx = target.IndexOf('?');
                if (qIdx >= 0)
                {
                    ctx.Path = target.Substring(0, qIdx);
                    string qs = target.Substring(qIdx + 1);
                    foreach (string pair in qs.Split('&'))
                    {
                        if (pair.Length == 0) continue;
                        int eq = pair.IndexOf('=');
                        if (eq < 0) ctx.Query[Uri.UnescapeDataString(pair)] = "";
                        else ctx.Query[Uri.UnescapeDataString(pair.Substring(0, eq))] = Uri.UnescapeDataString(pair.Substring(eq + 1));
                    }
                }
                else ctx.Path = target;

                IPEndPoint rep = client.Client.RemoteEndPoint as IPEndPoint;
                ctx.RemoteIp = rep != null ? rep.Address.ToString() : "";

                while (true)
                {
                    string line = ReadLine(s);
                    if (line == null || line.Length == 0) break;
                    int colon = line.IndexOf(':');
                    if (colon > 0)
                    {
                        string k = line.Substring(0, colon).Trim();
                        string v = line.Substring(colon + 1).Trim();
                        ctx.Headers[k] = v;
                    }
                }

                long len = 0;
                string cl;
                if (ctx.Headers.TryGetValue("Content-Length", out cl))
                {
                    long.TryParse(cl, out len);
                    if (len < 0) len = 0;
                }
                ctx.ContentLength = len;
                ctx.Body = new BodyStream(s, len);

                try
                {
                    if (Handler != null) Handler(ctx);
                }
                catch (Exception ex)
                {
                    if (!ctx.Handled) ctx.Respond(500, "{\"message\":" + Json.Q(ex.Message) + "}");
                }

                if (!ctx.Handled) ctx.Respond(404, "{\"message\":\"not found\"}");

                // 冲掉未读完的请求体，避免连接被 RST
                try
                {
                    byte[] tmp = new byte[16384];
                    long left = len;
                    while (left > 0)
                    {
                        int n = ctx.Body.Read(tmp, 0, (int)Math.Min(tmp.Length, left));
                        if (n <= 0) break;
                        left -= n;
                    }
                }
                catch { }

                WriteResponse(s, ctx);
                try { s.Flush(); } catch { }
            }
            catch (Exception ex) { Diag.W("serve ex: " + ex.Message); }
            finally
            {
                try { if (net != null) net.Close(); } catch { }
                try { client.Close(); } catch { }
            }
        }

        static string Reason(int code)
        {
            switch (code)
            {
                case 200: return "OK";
                case 204: return "No Content";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 409: return "Conflict";
                case 422: return "Unprocessable Entity";
                case 429: return "Too Many Requests";
                default: return "Internal Server Error";
            }
        }

        static void WriteResponse(Stream s, HttpCtx ctx)
        {
            byte[] body = ctx.Json == null ? new byte[0] : Encoding.UTF8.GetBytes(ctx.Json);
            StringBuilder sb = new StringBuilder();
            sb.Append("HTTP/1.1 ").Append(ctx.Status).Append(" ").Append(Reason(ctx.Status)).Append("\r\n");
            if (body.Length > 0) sb.Append("Content-Type: application/json; charset=utf-8\r\n");
            sb.Append("Content-Length: ").Append(body.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("Connection: close\r\n");
            sb.Append("\r\n");
            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            s.Write(head, 0, head.Length);
            if (body.Length > 0) s.Write(body, 0, body.Length);
        }

        static string ReadLine(Stream s)
        {
            List<byte> buf = new List<byte>(128);
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0) return buf.Count == 0 ? null : Encoding.UTF8.GetString(buf.ToArray());
                if (b == 10)
                {
                    if (buf.Count > 0 && buf[buf.Count - 1] == 13) buf.RemoveAt(buf.Count - 1);
                    return Encoding.UTF8.GetString(buf.ToArray());
                }
                buf.Add((byte)b);
                if (buf.Count > 16384) return Encoding.UTF8.GetString(buf.ToArray());
            }
        }
    }

    // ============================================================ 组播发现
    class Discovery
    {
        public const string Group = "224.0.0.167";
        public const int MulticastPort = 53317;
        UdpClient _udp;
        Thread _rx;
        int _port;
        volatile bool _running;
        public Func<string> BuildAnnounce;
        public Action<Peer> OnPeerSeen;
        public Action<string, int, string> OnAnnounce;  // ip, port, raw json
        readonly List<UdpClient> _senders = new List<UdpClient>();

        public void Start(int port)
        {
            Stop();
            _port = MulticastPort;
            UdpClient u = new UdpClient();
            u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try { u.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true); } catch { }
            u.Client.Bind(new IPEndPoint(IPAddress.Any, MulticastPort));
            IPAddress group = IPAddress.Parse(Group);
            try { u.JoinMulticastGroup(group); } catch { }
            foreach (string ip in LocalIPv4())
            {
                try { u.JoinMulticastGroup(group, IPAddress.Parse(ip)); } catch { }
            }
            _udp = u;
            _running = true;
            _rx = new Thread(ReceiveLoop);
            _rx.IsBackground = true;
            _rx.Name = "discovery-rx";
            _rx.Start();

            _senders.Clear();
            foreach (string ip in LocalIPv4())
            {
                try
                {
                    UdpClient s = new UdpClient(new IPEndPoint(IPAddress.Parse(ip), 0));
                    try { s.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 3); } catch { }
                    try { s.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true); } catch { }
                    _senders.Add(s);
                }
                catch { }
            }
        }

        public void Stop()
        {
            _running = false;
            try { if (_udp != null) _udp.Close(); } catch { }
            _udp = null;
            foreach (UdpClient s in _senders) { try { s.Close(); } catch { } }
            _senders.Clear();
        }

        public void Announce()
        {
            if (BuildAnnounce == null) return;
            byte[] data;
            try { data = Encoding.UTF8.GetBytes(BuildAnnounce()); }
            catch { return; }
            IPEndPoint ep = new IPEndPoint(IPAddress.Parse(Group), _port);
            UdpClient u = _udp;
            if (u != null)
            {
                try { u.Send(data, data.Length, ep); } catch { }
            }
            for (int i = 0; i < _senders.Count; i++)
            {
                try { _senders[i].Send(data, data.Length, ep); } catch { }
            }
        }

        void ReceiveLoop()
        {
            UdpClient u = _udp;
            while (_running && u != null)
            {
                try
                {
                    IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = u.Receive(ref ep);
                    if (data == null || data.Length == 0) continue;
                    string json = Encoding.UTF8.GetString(data);
                    if (OnAnnounce != null) OnAnnounce(ep.Address.ToString(), ep.Port, json);
                }
                catch
                {
                    if (!_running) break;
                    Thread.Sleep(50);
                }
            }
        }

        public static List<string> LocalIPv4()
        {
            List<string> list = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;
                        list.Add(ua.Address.ToString());
                    }
                }
            }
            catch { }
            return list;
        }
    }
}
