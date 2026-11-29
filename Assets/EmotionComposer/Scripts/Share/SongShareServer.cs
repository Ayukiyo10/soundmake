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
        /// <summary>確認用ページ(/preview)の2つ目のボタンの文字</summary>
        public string LoopLabel = "ループ版を保存する";

        // ---- 見た目(CSS の色の書き方: #rrggbb や rgba(r,g,b,a)) ----
        public string BackgroundTop = "#1b1e3a";
        public string BackgroundBottom = "#3a2a55";
        public string TextColor = "#f4f2ff";
        public string ButtonColor = "#ffd36e";
        public string ButtonTextColor = "#1b1e3a";
        public string SubButtonColor = "rgba(255,255,255,0.14)";
        public string SubButtonTextColor = "#f4f2ff";
        public int TitleSize = 26;
        public int SubtitleSize = 16;
        public int ButtonFontSize = 19;
        public int SubButtonFontSize = 19;
        public int NoteSize = 13;
        /// <summary>ボタンの幅(ページの幅に対する %)と、色のボタンの上下の余白(px)</summary>
        public int ButtonWidth = 100, SubButtonWidth = 100;
        public int ButtonPadding = 18, SubButtonPadding = 18;
        /// <summary>文字の位置のずれ(px。X は右へ、Y は上へ)</summary>
        public float TitleOffsetX, TitleOffsetY, SubtitleOffsetX, SubtitleOffsetY;
        public float ButtonLabelOffsetX, ButtonLabelOffsetY, SubButtonLabelOffsetX, SubButtonLabelOffsetY;
        public float NoteOffsetX, NoteOffsetY;
        public float HeaderOffsetX, HeaderOffsetY;
        /// <summary>見出しの上の絵と見出しの間(px。マイナスで重なる)</summary>
        public int HeaderSpacing = 16;
        /// <summary>ページで使うフォント(.ttf / .otf のバイト列。null ならスマホのフォント)</summary>
        public byte[] FontData;
        /// <summary>"font/ttf" か "font/otf"</summary>
        public string FontMime = "font/ttf";
        /// <summary>0 = すべての文字、1 = 見出しだけ、2 = 見出しとボタン</summary>
        public int FontScope;
        public bool ShowPlayer = true;
        /// <summary>見出しの上に出す絵(PNG のバイト列。null なら出さない)</summary>
        public byte[] HeaderImage;
        /// <summary>見出しの上の絵の幅(画面幅に対する %)</summary>
        public int HeaderImageWidth = 70;
        /// <summary>背景の絵(PNG のバイト列。null ならグラデーション)</summary>
        public byte[] BackgroundImage;
        /// <summary>背景の絵の上端・下端の色(画面の外側やブラウザのバーの裏を同じ色でうめる。null なら上下のグラデーションの色)</summary>
        public string EdgeTopColor, EdgeBottomColor;
        /// <summary>1つ目のボタン(曲を保存する)の絵(PNG。null なら色のボタン)と、その縦横のピクセル数</summary>
        public byte[] ButtonImage;
        public int ButtonImageWidth, ButtonImageHeight;
        /// <summary>2つ目のボタン(ループ版)の絵</summary>
        public byte[] SubButtonImage;
        public int SubButtonImageWidth, SubButtonImageHeight;
        /// <summary>ボタンの絵の上にも文字を出す(絵に文字を描いたときは false)</summary>
        public bool ShowLabelOnButtonImage = true;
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
            else if (target == "/img/header" && Page?.HeaderImage != null)
                WriteBytes(stream, "image/png", Page.HeaderImage, head);
            else if (target == "/img/bg" && Page?.BackgroundImage != null)
                WriteBytes(stream, "image/png", Page.BackgroundImage, head);
            else if (target == "/font" && Page?.FontData != null)
                WriteBytes(stream, Page.FontMime ?? "font/ttf", Page.FontData, head);
            else if (target == "/img/btn" && Page?.ButtonImage != null)
                WriteBytes(stream, "image/png", Page.ButtonImage, head);
            else if (target == "/img/btn2" && Page?.SubButtonImage != null)
                WriteBytes(stream, "image/png", Page.SubButtonImage, head);
            else if (target == "/preview")
                WriteText(stream, 200, "OK", "text/html; charset=utf-8", BuildPreviewHtml(Page, false), head); // 見た目の確認用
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

        private static void WriteBytes(Stream stream, string contentType, byte[] bytes, bool headOnly)
        {
            WriteHead(stream, 200, "OK", contentType, bytes.Length, null);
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

        private static int Clamp(int percent) => Math.Max(10, Math.Min(100, percent));

        /// <summary>要素を見た目だけずらす(まわりの並びは変えない)</summary>
        private static string Shift(string sel, float x, float y)
        {
            if (Math.Abs(x) < 0.01f && Math.Abs(y) < 0.01f) return "";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return sel + "{position:relative;left:" + x.ToString("0.#", ci) + "px;top:" + (-y).ToString("0.#", ci) + "px}";
        }

        private static string BuildStyle(SharePageText p, string bgUrl, string btnUrl = null, string btn2Url = null, string fontUrl = null)
        {
            // 自分のフォント(読み込むまではスマホのフォントで表示し、届いたら切り替わる)
            string fontCss = "";
            if (fontUrl != null)
            {
                string fmt = p.FontMime == "font/otf" ? "opentype" : "truetype";
                string sel = p.FontScope == 1 ? "h1" : p.FontScope == 2 ? "h1,.btn" : "body,.btn";
                // 一部のフォントは英字の詰め(カーニング)情報がこわれていて「Andro id」のように間があくので、詰めは使わない
                fontCss = "@font-face{font-family:'PageFont';src:url('" + fontUrl + "') format('" + fmt + "');font-display:swap}" +
                          sel + "{font-family:'PageFont',-apple-system,BlinkMacSystemFont,'Hiragino Sans','Noto Sans JP',sans-serif;" +
                          "font-kerning:none;font-feature-settings:'kern' 0,'palt' 0}";
            }
            string ImgBtn(string sel, string url, int w, int h) => url == null ? "" :
                $"{sel}{{background:url('{url}') center/100% 100% no-repeat;border-radius:0;padding:0;" +
                $"aspect-ratio:{Math.Max(1, w)}/{Math.Max(1, h)};display:flex;align-items:center;justify-content:center;" +
                (p.ShowLabelOnButtonImage ? "" : "font-size:0;color:transparent;") + "}";
            string gradient = $"linear-gradient(160deg,{Css(p.BackgroundTop)},{Css(p.BackgroundBottom)})";
            string bg = bgUrl != null ? $"url('{bgUrl}') center/cover no-repeat,{gradient}" : gradient;
            return
                // 背景は画面に貼りつけた別の層に描く(スマホはスクロールやバーの出入りで背景の高さが変わり、境目が見えるため)。
                // 画面の外側(時計のあたり・バーの裏)は、ブラウザのふつうの色(白)のまま
                "html{background:#fff;min-height:100%}" +
                $"body::before{{content:'';position:fixed;left:0;top:0;width:100%;height:100vh;height:100lvh;z-index:-1;background:{bg}}}" +
                "body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;" +
                $"background:transparent;color:{Css(p.TextColor)};" +
                "font-family:-apple-system,BlinkMacSystemFont,'Hiragino Sans','Noto Sans JP',sans-serif}" +
                "main{width:min(88vw,420px);text-align:center;padding:32px 0}" +
                $".hero{{display:block;width:{Math.Max(5, Math.Min(100, p.HeaderImageWidth))}%;margin:0 auto {p.HeaderSpacing}px}}" +
                $"h1{{font-size:{Math.Max(10, p.TitleSize)}px;margin:0 0 8px}}p.sub{{opacity:.75;margin:0 0 28px;font-size:{Math.Max(8, p.SubtitleSize)}px}}" +
                "audio{width:100%;margin-bottom:24px}" +
                $".btn{{display:block;padding:18px;border-radius:999px;background:{Css(p.ButtonColor)};color:{Css(p.ButtonTextColor)};" +
                $"font-weight:bold;font-size:{Math.Max(8, p.ButtonFontSize)}px;text-decoration:none;margin-bottom:14px;white-space:pre-line;line-height:1.35}}" +
                $".btn.sub{{background:{Css(p.SubButtonColor)};color:{Css(p.SubButtonTextColor)};font-size:{Math.Max(8, p.SubButtonFontSize)}px}}" +
                $".note{{font-size:{Math.Max(8, p.NoteSize)}px;opacity:.7;line-height:1.7;margin-top:24px;white-space:pre-line}}" +
                Shift(".hero", p.HeaderOffsetX, p.HeaderOffsetY) +
                Shift("h1", p.TitleOffsetX, p.TitleOffsetY) +
                Shift("p.sub", p.SubtitleOffsetX, p.SubtitleOffsetY) +
                Shift(".btn.main span", p.ButtonLabelOffsetX, p.ButtonLabelOffsetY) +
                Shift(".btn.sub span", p.SubButtonLabelOffsetX, p.SubButtonLabelOffsetY) +
                Shift(".note", p.NoteOffsetX, p.NoteOffsetY) +
                $".btn.main{{width:{Clamp(p.ButtonWidth)}%;margin-left:auto;margin-right:auto;box-sizing:border-box;padding-top:{Math.Max(0, p.ButtonPadding)}px;padding-bottom:{Math.Max(0, p.ButtonPadding)}px}}" +
                $".btn.sub{{width:{Clamp(p.SubButtonWidth)}%;margin-left:auto;margin-right:auto;box-sizing:border-box;padding-top:{Math.Max(0, p.SubButtonPadding)}px;padding-bottom:{Math.Max(0, p.SubButtonPadding)}px}}" +
                ImgBtn(".btn.main", btnUrl, p.ButtonImageWidth, p.ButtonImageHeight) +
                ImgBtn(".btn.sub", btn2Url, p.SubButtonImageWidth, p.SubButtonImageHeight) +
                fontCss;
        }

        /// <summary>CSS に入れる色(" ; { } < > は入れない)</summary>
        private static string Css(string s)
        {
            if (string.IsNullOrEmpty(s)) return "transparent";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) if (c != '"' && c != ';' && c != '{' && c != '}' && c != '<' && c != '>' && c != '\\') sb.Append(c);
            return sb.ToString();
        }

        private static string BuildHtml(SharePageText p, string headerUrl, string bgUrl, string audioUrl, (string href, string label, string download)[] buttons,
            string btnUrl = null, string btn2Url = null, string fontUrl = null)
        {
            var sb = new StringBuilder(2048);
            sb.Append("<!doctype html><html lang=\"ja\"><head><meta charset=\"utf-8\">");
            sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1,viewport-fit=cover\">");
            sb.Append("<title>").Append(Html(p.Title)).Append("</title><style>").Append(BuildStyle(p, bgUrl, btnUrl, btn2Url, fontUrl)).Append("</style></head><body><main>");
            if (headerUrl != null) sb.Append("<img class=\"hero\" alt=\"\" src=\"").Append(headerUrl).Append("\">");
            sb.Append("<h1>").Append(Html(p.Title)).Append("</h1>");
            sb.Append("<p class=\"sub\">").Append(Html(p.Subtitle)).Append("</p>");
            if (p.ShowPlayer) sb.Append("<audio controls preload=\"none\"").Append(audioUrl != null ? " src=\"" + audioUrl + "\"" : "").Append("></audio>");
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                sb.Append("<a class=\"btn").Append(i == 0 ? " main" : " sub").Append("\" href=\"").Append(b.href).Append('"');
                if (b.download != null) sb.Append(" download=\"").Append(Html(b.download)).Append('"');
                sb.Append("><span>").Append(Html(b.label)).Append("</span></a>");
            }
            if (!string.IsNullOrEmpty(p.Note)) sb.Append("<p class=\"note\">").Append(Html(p.Note)).Append("</p>");
            sb.Append("</main></body></html>");
            return sb.ToString();
        }

        private string BuildPage(string token, Entry entry)
        {
            var p = Page ?? new SharePageText();
            var buttons = new (string, string, string)[entry.Files.Length];
            for (int i = 0; i < entry.Files.Length; i++)
                buttons[i] = ("/f/" + token + "/" + i, entry.Files[i].Label, entry.Files[i].DownloadName);
            return BuildHtml(p, p.HeaderImage != null ? "/img/header" : null, p.BackgroundImage != null ? "/img/bg" : null,
                "/p/" + token + "/0", buttons,
                p.ButtonImage != null ? "/img/btn" : null, p.SubButtonImage != null ? "/img/btn2" : null,
                p.FontData != null ? "/font" : null);
        }

        /// <summary>
        /// 見た目の確認用ページ(曲なし)。inlineImages=true なら絵をページに埋め込む(ファイルにしてブラウザで開く用)。
        /// </summary>
        public static string BuildPreviewHtml(SharePageText p, bool inlineImages)
        {
            p ??= new SharePageText();
            string header = p.HeaderImage == null ? null : inlineImages ? "data:image/png;base64," + Convert.ToBase64String(p.HeaderImage) : "/img/header";
            string bg = p.BackgroundImage == null ? null : inlineImages ? "data:image/png;base64," + Convert.ToBase64String(p.BackgroundImage) : "/img/bg";
            string Img(byte[] b, string route) => b == null ? null : inlineImages ? "data:image/png;base64," + Convert.ToBase64String(b) : route;
            var buttons = new[] { ("#", p.DownloadLabel, (string)null), ("#", p.LoopLabel, (string)null) };
            string font = p.FontData == null ? null : inlineImages ? "data:" + (p.FontMime ?? "font/ttf") + ";base64," + Convert.ToBase64String(p.FontData) : "/font";
            return BuildHtml(p, header, bg, null, buttons, Img(p.ButtonImage, "/img/btn"), Img(p.SubButtonImage, "/img/btn2"), font);
        }

        private string BuildMessagePage(string message)
        {
            var p = Page ?? new SharePageText();
            return "<!doctype html><html lang=\"ja\"><head><meta charset=\"utf-8\">" +
                   "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><style>" + BuildStyle(p, p.BackgroundImage != null ? "/img/bg" : null) +
                   "</style></head><body><main><p>" + Html(message) + "</p></main></body></html>";
        }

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
