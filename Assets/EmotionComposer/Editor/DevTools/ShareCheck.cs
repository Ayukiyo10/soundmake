using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace EmotionComposer.DevTools
{
    /// <summary>開発用:スマホの代わりに、QRコードのURL(LANのアドレス)へ実際にアクセスして確かめる</summary>
    internal static class ShareCheck
    {
        public static string Run(string url)
        {
            try
            {
                var uri = new Uri(url);
                string token = uri.AbsolutePath.Substring(3);
                var sb = new StringBuilder();
                var page = Get(uri.Host, uri.Port, uri.AbsolutePath, null, out string pageHeader);
                string html = Encoding.UTF8.GetString(page);
                sb.Append($"page {StatusLine(pageHeader)} {page.Length}B hasLink={html.Contains("/f/" + token + "/1")}; ");
                sb.Append($"buttons={CountOf(html, "class=\"btn")}; ");
                var part = Get(uri.Host, uri.Port, "/p/" + token + "/0", "Range: bytes=0-1", out string partHeader);
                sb.Append($"range {StatusLine(partHeader)} {part.Length}B; ");
                for (int i = 0; i < 2; i++)
                {
                    var file = Get(uri.Host, uri.Port, "/f/" + token + "/" + i, null, out string fileHeader);
                    bool riff = file.Length > 12 && file[0] == 'R' && file[1] == 'I' && file[2] == 'F' && file[3] == 'F';
                    sb.Append($"file{i} {StatusLine(fileHeader)} {file.Length}B riff={riff} attachment={fileHeader.Contains("attachment")}; ");
                }
                return sb.ToString();
            }
            catch (Exception e)
            {
                return "ERROR " + e.GetType().Name + ": " + e.Message;
            }
        }

        private static int CountOf(string s, string part)
        {
            int n = 0;
            for (int i = s.IndexOf(part, StringComparison.Ordinal); i >= 0; i = s.IndexOf(part, i + 1, StringComparison.Ordinal)) n++;
            return n;
        }

        private static string StatusLine(string header)
        {
            int i = header.IndexOf('\r');
            return i > 0 ? header.Substring(0, i) : header;
        }

        private static byte[] Get(string host, int port, string path, string extra, out string header)
        {
            using (var client = new TcpClient())
            {
                client.ReceiveTimeout = 5000;
                client.Connect(host, port);
                var stream = client.GetStream();
                byte[] req = Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: {host}\r\n" + (extra != null ? extra + "\r\n" : "") + "\r\n");
                stream.Write(req, 0, req.Length);
                var all = new MemoryStream();
                var buf = new byte[65536];
                int n;
                while ((n = stream.Read(buf, 0, buf.Length)) > 0) all.Write(buf, 0, n);
                byte[] data = all.ToArray();
                for (int i = 0; i + 3 < data.Length; i++)
                {
                    if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n')
                    {
                        header = Encoding.ASCII.GetString(data, 0, i);
                        var body = new byte[data.Length - i - 4];
                        Array.Copy(data, i + 4, body, 0, body.Length);
                        return body;
                    }
                }
                header = "(no header)";
                return new byte[0];
            }
        }
    }
}
