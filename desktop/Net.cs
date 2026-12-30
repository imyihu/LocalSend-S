using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace LSApple
{
    // ============================================================ HTTP/HTTPS 客户端（自实现，支持客户端证书）
    static class Http
    {
        [ThreadStatic]
        static string _expect;

        public static X509Certificate2 ClientCert;

        public static void Init() { }

        public static void SetExpectedFingerprint(string fp) { _expect = fp; }

        class Url
        {
            public bool Tls;
            public string Host = "";
            public int Port;
            public string Path = "/";
        }

        static Url Parse(string url)
        {
            Url u = new Url();
            string s = url;
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) { u.Tls = true; s = s.Substring(8); u.Port = 443; }
            else if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) { s = s.Substring(7); u.Port = 80; }
            int slash = s.IndexOf('/');
            string hostport = slash >= 0 ? s.Substring(0, slash) : s;
            u.Path = slash >= 0 ? s.Substring(slash) : "/";
            int colon = hostport.LastIndexOf(':');
            if (colon > 0)
            {
                int p;
                if (int.TryParse(hostport.Substring(colon + 1), out p)) { u.Port = p; u.Host = hostport.Substring(0, colon); }
                else u.Host = hostport;
            }
            else u.Host = hostport;
            return u;
        }

        static Stream Connect(Url u, int timeoutMs)
        {
            TcpClient t = new TcpClient();
            IAsyncResult ar = t.BeginConnect(u.Host, u.Port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
            {
                try { t.Close(); } catch { }
                throw new TimeoutException("connect timeout");
            }
            t.EndConnect(ar);
            t.NoDelay = true;
            Stream s = t.GetStream();
            if (!u.Tls) return s;

            SslStream ssl = new SslStream(s, false, delegate (object a, X509Certificate c, X509Chain ch, SslPolicyErrors er)
            {
                string expect = _expect;
                if (string.IsNullOrEmpty(expect)) return true;
                try
                {
                    X509Certificate2 c2 = c as X509Certificate2;
                    byte[] raw = c2 != null ? c2.RawData : c.GetRawCertData();
                    return string.Equals(Util.Sha256Hex(raw), expect, StringComparison.OrdinalIgnoreCase);
                }
                catch { return false; }
            }, delegate (object a, string host, X509CertificateCollection local, X509Certificate remote, string[] acceptable)
            {
                X509Certificate2 cc = ClientCert;
                if (cc != null) return cc;
                if (local != null && local.Count > 0) return local[0];
                return null;
            });
            try
            {
                ssl.AuthenticateAsClient(u.Host, new X509CertificateCollection(), SslProtocols.Tls12, false);
            }
            catch (Exception)
            {
                try { ssl.Dispose(); } catch { }
                try { t.Close(); } catch { }
                throw;
            }
            ssl.ReadTimeout = Math.Max(timeoutMs, 15000);
            ssl.WriteTimeout = Math.Max(timeoutMs, 30000);
            return ssl;
        }

        static byte[] ReadAll(Stream s)
        {
            MemoryStream ms = new MemoryStream();
            byte[] buf = new byte[32768];
            try
            {
                while (true)
                {
                    int n = s.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    ms.Write(buf, 0, n);
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            return ms.ToArray();
        }

        public static byte[] Dechunk(byte[] data)
        {
            MemoryStream outMs = new MemoryStream();
            int i = 0;
            while (i < data.Length)
            {
                int lineEnd = -1;
                for (int k = i; k + 1 < data.Length; k++)
                {
                    if (data[k] == 13 && data[k + 1] == 10) { lineEnd = k; break; }
                }
                if (lineEnd < 0) break;
                string sizeLine = Encoding.ASCII.GetString(data, i, lineEnd - i).Trim();
                int semi = sizeLine.IndexOf(';');
                if (semi >= 0) sizeLine = sizeLine.Substring(0, semi);
                int size;
                try { size = Convert.ToInt32(sizeLine, 16); } catch { break; }
                int start = lineEnd + 2;
                if (size <= 0) break;
                int take = Math.Min(size, data.Length - start);
                if (take <= 0) break;
                outMs.Write(data, start, take);
                i = start + size + 2;
            }
            return outMs.ToArray();
        }

        static Resp Finish(byte[] raw)
        {
            Resp r = new Resp();
            int headEnd = -1;
            for (int k = 0; k + 3 < raw.Length; k++)
            {
                if (raw[k] == 13 && raw[k + 1] == 10 && raw[k + 2] == 13 && raw[k + 3] == 10) { headEnd = k; break; }
            }
            if (headEnd < 0)
            {
                r.Code = 0;
                r.Error = "bad response";
                return r;
            }
            string head = Encoding.UTF8.GetString(raw, 0, headEnd);
            string[] lines = head.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length > 0)
            {
                string[] parts = lines[0].Split(' ');
                int code;
                if (parts.Length >= 2 && int.TryParse(parts[1], out code)) r.Code = code;
            }
            bool chunked = false;
            long clen = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                int c = lines[i].IndexOf(':');
                if (c <= 0) continue;
                string key = lines[i].Substring(0, c).Trim().ToLowerInvariant();
                string val = lines[i].Substring(c + 1).Trim();
                if (key == "transfer-encoding" && val.ToLowerInvariant().Contains("chunked")) chunked = true;
                else if (key == "content-length")
                {
                    long l;
                    if (long.TryParse(val, out l)) clen = l;
                }
            }
            int bodyStart = headEnd + 4;
            byte[] body = new byte[raw.Length - bodyStart];
            Array.Copy(raw, bodyStart, body, 0, body.Length);
            if (chunked) body = Dechunk(body);
            else if (clen >= 0 && body.Length > clen) { byte[] t = new byte[clen]; Array.Copy(body, t, (int)clen); body = t; }
            r.Body = Encoding.UTF8.GetString(body);
            return r;
        }

        public static Resp Send(string url, string method, string json, int timeoutMs)
        {
            byte[] body = null;
            string ctype = null;
            if (json != null)
            {
                body = Encoding.UTF8.GetBytes(json);
                ctype = "application/json; charset=utf-8";
            }
            return Do(url, method, body, ctype, timeoutMs, null, null);
        }

        public static Resp UploadFile(string url, string path, long size, Action<long> progress)
        {
            return Do(url, "POST", null, "application/octet-stream", 30000, path, progress);
        }

        static Resp Do(string url, string method, byte[] body, string ctype, int timeoutMs, string filePath, Action<long> progress)
        {
            Stream s = null;
            try
            {
                Url u = Parse(url);
                s = Connect(u, timeoutMs);
                long len = body != null ? body.Length : 0;
                FileStream fs = null;
                if (filePath != null)
                {
                    fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, false);
                    len = fs.Length;
                }
                StringBuilder head = new StringBuilder();
                head.Append(method).Append(" ").Append(u.Path).Append(" HTTP/1.1\r\n");
                head.Append("Host: ").Append(u.Host).Append(":").Append(u.Port).Append("\r\n");
                head.Append("User-Agent: LocalSend\r\n");
                head.Append("Accept: */*\r\n");
                head.Append("Connection: close\r\n");
                if (ctype != null) head.Append("Content-Type: ").Append(ctype).Append("\r\n");
                head.Append("Content-Length: ").Append(len).Append("\r\n\r\n");
                byte[] hb = Encoding.UTF8.GetBytes(head.ToString());
                s.Write(hb, 0, hb.Length);
                if (body != null && body.Length > 0) s.Write(body, 0, body.Length);
                if (fs != null)
                {
                    byte[] buf = new byte[65536];
                    long sent = 0;
                    int n;
                    while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                    {
                        s.Write(buf, 0, n);
                        sent += n;
                        if (progress != null) progress(sent);
                    }
                    fs.Dispose();
                    fs = null;
                }
                s.Flush();
                return Finish(ReadAll(s));
            }
            catch (Exception ex)
            {
                Resp e = new Resp();
                e.Code = 0;
                e.Error = ex.Message;
                return e;
            }
            finally
            {
                try { if (s != null) s.Dispose(); } catch { }
            }
        }
    }
}
