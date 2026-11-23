using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace EmotionComposer.Share
{
    /// <summary>配るファイル1つ分(ページにボタンが1つ並ぶ)</summary>
    public sealed class ShareFile
    {
        public string Path;
        /// <summary>ボタンに出す文字</summary>
        public string Label;
        /// <summary>スマホに保存されるファイル名</summary>
        public string DownloadName;

        public ShareFile(string path, string label, string downloadName)
        {
            Path = path;
            Label = label;
            DownloadName = downloadName;
        }
    }

    /// <summary>スマホに表示するページの文言</summary>
    public sealed class SharePageText
    {
        public string Title = "あなただけの曲";
        public string Subtitle = "ゲームで作った曲です";
        public string DownloadLabel = "曲を保存する";
        public string Note = "";
        public string NotFound = "曲が見つかりませんでした。もう一度QRコードを読み取ってください。";
    }

    /// <summary>
    /// 会場のWi-Fi内で曲を配る小さなHTTPサーバー(外部ライブラリなし)。
    /// ・/s/{token}     … スマホ用のページ(試聴+ファイルごとの保存ボタン)
    /// ・/p/{token}/{n} … 試聴用(Range 対応。iPhone の再生に必要)
    /// ・/f/{token}/{n} … 保存用(ダウンロードとして渡す)
    /// 登録したファイル以外は返さない。token は推測できない乱数。
    /// 通信は別スレッドで行う(Unity の API は使わない)。
    /// </summary>
    public sealed class SongShareServer : IDisposable
    {
        private const int MaxHeaderBytes = 8192;
        private const int MaxConcurrent = 16;
        private const int TokenLength = 10;
        // 読み間違えやすい文字(0/O, 1/l/I)は使わない
        private const string TokenChars = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private sealed class Entry
        {
            public ShareFile[] Files;
        }

        private readonly object _lock = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private readonly Queue<string> _order = new Queue<string>();
        private readonly RandomNumberGenerator _rng = RandomNumberGenerator.Create();
        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;
        private int _active;

        /// <summary>覚えておく曲の数(古いものから忘れる。ファイルは消さない)</summary>
        public int MaxEntries { get; set; } = 50;
        public SharePageText Page { get; set; } = new SharePageText();
        /// <summary>待ち受けているポート</summary>
        public int Port { get; private set; }
        public bool IsRunning => _running;
        /// <summary>通信中の例外(別スレッドから。ログ出力用)</summary>
        public event Action<string> Error;

        /// <summary>
        /// 待ち受けを始める。port が使われていれば port+1, +2 … と portTries 回まで試す。
        /// port=0 なら空いているポートを OS に選ばせる。
        /// </summary>
        public bool Start(IPAddress bindAddress, int port, int portTries, out string error)
        {
            error = null;
            if (_running) return true;
            int tries = Math.Max(1, port == 0 ? 1 : portTries);
            for (int i = 0; i < tries; i++)
            {
                try
                {
                    var listener = new TcpListener(bindAddress, port == 0 ? 0 : port + i);
                    listener.Start(32);
                    _listener = listener;
                    Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    break;
                }
                catch (SocketException e)
                {
                    error = e.Message;
                }
            }
            if (_listener == null) return false;
            error = null;
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "SongShareServer" };
            _acceptThread.Start();
            return true;
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            try { _listener?.Stop(); } catch (SocketException) { }
            _listener = null;
            _acceptThread?.Join(1000);
            _acceptThread = null;
        }

        public void Dispose()
        {
            Stop();
            _rng.Dispose();
        }

        /// <summary>ファイル1つを登録して、URL に使う token を返す。</summary>
        public string Register(string filePath, string downloadName) =>
            Register(new ShareFile(filePath, Page != null ? Page.DownloadLabel : "保存する", downloadName));

        /// <summary>ファイルをまとめて登録して、URL に使う token を返す(1ページに並ぶ)。</summary>
        public string Register(params ShareFile[] files)
        {
            if (files == null || files.Length == 0) throw new ArgumentException("ファイルがありません", nameof(files));
            var copies = new ShareFile[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                var f = files[i] ?? throw new ArgumentNullException(nameof(files));
                if (string.IsNullOrEmpty(f.Path)) throw new ArgumentException("パスが空です", nameof(files));
                copies[i] = new ShareFile(f.Path, f.Label ?? "", SafeFileName(f.DownloadName ?? System.IO.Path.GetFileName(f.Path)));
            }
            string token = NewToken();
            lock (_lock)
            {
                _entries[token] = new Entry { Files = copies };
                _order.Enqueue(token);
                while (_order.Count > Math.Max(1, MaxEntries)) _entries.Remove(_order.Dequeue());
            }
            return token;
        }

        public static string PagePath(string token) => "/s/" + token;

        private string NewToken()
        {
            var bytes = new byte[TokenLength];
            var sb = new StringBuilder(TokenLength);
            _rng.GetBytes(bytes);
            foreach (byte b in bytes) sb.Append(TokenChars[b % TokenChars.Length]);
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // 通信(別スレッド)
        // ------------------------------------------------------------------

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (Exception)
                {
                    // Stop() で閉じたとき
                    if (!_running) return;
                    continue;
                }

                if (Interlocked.Increment(ref _active) > MaxConcurrent)
                {
                    Interlocked.Decrement(ref _active);
                    client.Close();
                    continue;
                }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try { Handle(client); }
                    catch (IOException) { } // スマホ側が途中で閉じた
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { }
                    catch (Exception e) { Error?.Invoke(e.ToString()); }
                    finally
                    {
                        client.Close();
                        Interlocked.Decrement(ref _active);
                    }
                });
            }
        }

        private void Handle(TcpClient client)
        {
            client.ReceiveTimeout = 5000;
            client.SendTimeout = 30000;
            var stream = client.GetStream();

            string header = ReadHeader(stream);
            if (header == null) return;
            string[] lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] request = lines[0].Split(' ');
            if (request.Length < 3)
            {
                WriteText(stream, 400, "Bad Request", "text/plain", "bad request", true);
                return;
            }
            string method = request[0];
            bool head = method == "HEAD";
            if (method != "GET" && !head)
            {
                WriteText(stream, 405, "Method Not Allowed", "text/plain", "method not allowed", head);
                return;
            }

            string target = request[1];
            int q = target.IndexOf('?');
            if (q >= 0) target = target.Substring(0, q);

            string range = null;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("Range:", StringComparison.OrdinalIgnoreCase))
                    range = lines[i].Substring(6).Trim();
            }

            if (TryPage(target, out Entry entry, out string token))
                WriteText(stream, 200, "OK", "text/html; charset=utf-8", BuildPage(token, entry), head);
            else if (TryFile(target, "/p/", out ShareFile file))
                WriteFile(stream, file, range, false, head);
            else if (TryFile(target, "/f/", out file))
                WriteFile(stream, file, range, true, head);
            else if (target == "/ping")
                WriteText(stream, 200, "OK", "text/plain; charset=utf-8", "ok", head); // つながっているかの確認用
            else if (target == "/favicon.ico")
                WriteText(stream, 404, "Not Found", "text/plain", "", head);
            else
                WriteText(stream, 404, "Not Found", "text/html; charset=utf-8", BuildMessagePage(Page.NotFound), head);
        }

        private bool TryPage(string target, out Entry entry, out string token)
        {
            entry = null;
            token = null;
            if (!target.StartsWith("/s/", StringComparison.Ordinal)) return false;
            token = target.Substring(3);
            lock (_lock)
            {
                return _entries.TryGetValue(token, out entry);
            }
        }

        /// <summary>{prefix}{token}/{番号} のファイルを探す</summary>
        private bool TryFile(string target, string prefix, out ShareFile file)
        {
            file = null;
            if (!target.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string rest = target.Substring(prefix.Length);
            int slash = rest.IndexOf('/');
            if (slash <= 0) return false;
            string token = rest.Substring(0, slash);
            if (!int.TryParse(rest.Substring(slash + 1), out int index)) return false;
            Entry entry;
            lock (_lock)
            {
                if (!_entries.TryGetValue(token, out entry)) return false;
            }
            if (index < 0 || index >= entry.Files.Length) return false;
            file = entry.Files[index];
            return File.Exists(file.Path);
        }

        private static string ReadHeader(NetworkStream stream)
        {
            var buf = new byte[MaxHeaderBytes];
            int len = 0;
            while (len < buf.Length)
            {
                int n = stream.Read(buf, len, buf.Length - len);
                if (n <= 0) return null;
                len += n;
                for (int i = Math.Max(0, len - n - 3); i + 3 < len; i++)
                {
                    if (buf[i] == '\r' && buf[i + 1] == '\n' && buf[i + 2] == '\r' && buf[i + 3] == '\n')
                        return Encoding.ASCII.GetString(buf, 0, i);
                }
            }
            return null; // 大きすぎる
        }

        private static void WriteHead(Stream stream, int status, string reason, string contentType, long length, string extra)
        {
            var sb = new StringBuilder(256);
            sb.Append("HTTP/1.1 ").Append(status).Append(' ').Append(reason).Append("\r\n");
            sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
            sb.Append("Content-Length: ").Append(length).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("Connection: close\r\n");
            if (!string.IsNullOrEmpty(extra)) sb.Append(extra);
            sb.Append("\r\n");
            byte[] bytes = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(bytes, 0, bytes.Length);
        }

        private static void WriteText(Stream stream, int status, string reason, string contentType, string body, bool headOnly)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? "");
            WriteHead(stream, status, reason, contentType, bytes.Length, null);
            if (!headOnly) stream.Write(bytes, 0, bytes.Length);
        }

        private static void WriteFile(Stream stream, ShareFile entry, string range, bool asDownload, bool headOnly)
        {
            using (var file = new FileStream(entry.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long total = file.Length;
                long start = 0, end = total - 1;
                bool partial = false;
                if (range != null)
                {
                    if (!TryParseRange(range, total, out start, out end))
                    {
                        WriteHead(stream, 416, "Range Not Satisfiable", "text/plain", 0, $"Content-Range: bytes */{total}\r\n");
                        return;
                    }
                    partial = true;
                }

                var extra = new StringBuilder();
                extra.Append("Accept-Ranges: bytes\r\n");
                if (partial) extra.Append($"Content-Range: bytes {start}-{end}/{total}\r\n");
                extra.Append(asDownload
                    ? $"Content-Disposition: attachment; filename=\"{entry.DownloadName}\"\r\n"
                    : $"Content-Disposition: inline; filename=\"{entry.DownloadName}\"\r\n");
                long length = end - start + 1;
                WriteHead(stream, partial ? 206 : 200, partial ? "Partial Content" : "OK", "audio/wav", length, extra.ToString());
                if (headOnly) return;

                file.Position = start;
                var buf = new byte[64 * 1024];
                long remaining = length;
                while (remaining > 0)
                {
                    int n = file.Read(buf, 0, (int)Math.Min(buf.Length, remaining));
                    if (n <= 0) break;
                    stream.Write(buf, 0, n);
                    remaining -= n;
                }
            }
        }

        /// <summary>"bytes=a-b" / "bytes=a-" / "bytes=-n" を読む(複数範囲は先頭のみ)</summary>
        public static bool TryParseRange(string value, long total, out long start, out long end)
        {
            start = 0;
            end = total - 1;
            if (total <= 0 || value == null || !value.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return false;
            string spec = value.Substring(6).Split(',')[0].Trim();
            int dash = spec.IndexOf('-');
            if (dash < 0) return false;
            string a = spec.Substring(0, dash).Trim();
            string b = spec.Substring(dash + 1).Trim();
            if (a.Length == 0)
            {
                if (!long.TryParse(b, out long suffix) || suffix <= 0) return false;
                start = Math.Max(0, total - suffix);
                return true;
            }
            if (!long.TryParse(a, out start) || start < 0 || start >= total) return false;
            if (b.Length > 0)
            {
                if (!long.TryParse(b, out end) || end < start) return false;
                end = Math.Min(end, total - 1);
            }
            return true;
        }

        // ------------------------------------------------------------------
        // ページ
        // ------------------------------------------------------------------

        private const string Style =
            "body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;" +
            "background:linear-gradient(160deg,#1b1e3a,#3a2a55);color:#f4f2ff;" +
            "font-family:-apple-system,BlinkMacSystemFont,'Hiragino Sans','Noto Sans JP',sans-serif}" +
            "main{width:min(88vw,420px);text-align:center;padding:32px 0}" +
            "h1{font-size:26px;margin:0 0 8px}.sub{opacity:.75;margin:0 0 28px}" +
            "audio{width:100%;margin-bottom:24px}" +
            ".btn{display:block;padding:18px;border-radius:999px;background:#ffd36e;color:#1b1e3a;" +
            "font-weight:bold;font-size:19px;text-decoration:none;margin-bottom:14px}" +
            ".btn.sub{background:rgba(255,255,255,.14);color:#f4f2ff}" +
            ".note{font-size:13px;opacity:.7;line-height:1.7;margin-top:24px;white-space:pre-line}";

        private string BuildPage(string token, Entry entry)
        {
            var p = Page ?? new SharePageText();
            var sb = new StringBuilder(2048);
            sb.Append("<!doctype html><html lang=\"ja\"><head><meta charset=\"utf-8\">");
            sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            sb.Append("<title>").Append(Html(p.Title)).Append("</title><style>").Append(Style).Append("</style></head><body><main>");
            sb.Append("<h1>").Append(Html(p.Title)).Append("</h1>");
            sb.Append("<p class=\"sub\">").Append(Html(p.Subtitle)).Append("</p>");
            sb.Append("<audio controls preload=\"none\" src=\"/p/").Append(token).Append("/0\"></audio>");
            for (int i = 0; i < entry.Files.Length; i++)
            {
                var f = entry.Files[i];
                sb.Append("<a class=\"btn").Append(i == 0 ? "" : " sub").Append("\" href=\"/f/").Append(token).Append('/').Append(i);
                sb.Append("\" download=\"").Append(Html(f.DownloadName)).Append("\">").Append(Html(f.Label)).Append("</a>");
            }
            if (!string.IsNullOrEmpty(p.Note)) sb.Append("<p class=\"note\">").Append(Html(p.Note)).Append("</p>");
            sb.Append("</main></body></html>");
            return sb.ToString();
        }

        private static string BuildMessagePage(string message) =>
            "<!doctype html><html lang=\"ja\"><head><meta charset=\"utf-8\">" +
            "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><style>" + Style +
            "</style></head><body><main><p>" + Html(message) + "</p></main></body></html>";

        private static string Html(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        /// <summary>ダウンロード名は英数字と - _ . だけにする(ヘッダーに入れるため)</summary>
        private static string SafeFileName(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
                sb.Append((c < 128 && (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.')) ? c : '_');
            return sb.Length > 0 ? sb.ToString() : "song.wav";
        }
    }
}
