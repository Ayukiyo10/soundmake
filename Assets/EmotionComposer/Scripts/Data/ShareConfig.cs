using EmotionComposer.Share;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>スマホへの渡し方</summary>
    public enum ShareMode
    {
        [InspectorName("同じWi-Fi(ルーター)")] LocalNetwork = 0,
        [InspectorName("インターネット(トンネル)")] InternetTunnel = 1,
    }

    /// <summary>スマホのページで自分のフォントを使う範囲</summary>
    public enum PageFontScope
    {
        [InspectorName("すべての文字")] All = 0,
        [InspectorName("見出しだけ")] TitleOnly = 1,
        [InspectorName("見出しとボタン")] TitleAndButtons = 2,
    }

    /// <summary>
    /// 曲をスマホに持ち帰る(QRコード)の設定。
    /// ゲームを動かしているPCが会場のWi-Fi内で小さなWebサーバーになり、
    /// 保存した曲をスマホのブラウザから受け取れるようにする。
    /// </summary>
    [CreateAssetMenu(fileName = "ShareConfig", menuName = "EmotionComposer/Share Config")]
    public sealed class ShareConfig : ScriptableObject
    {
        [Header("サーバー")]
        [Tooltip("QRコードでスマホに渡す機能を使うか")]
        public bool enabled = true;
        [Tooltip("インターネット(トンネル):PCがネットにつながっていれば、スマホはモバイル通信のままで受け取れる。\n同じWi-Fi(ルーター):PCとスマホを同じルーターにつなぐ")]
        public ShareMode mode = ShareMode.InternetTunnel;
        [Tooltip("待ち受けるポート。使われていれば +1, +2 … と試す")]
        [Range(1024, 65000)] public int port = 8765;
        [Range(1, 50)] public int portTries = 10;
        [Tooltip("QRコードに入れるアドレスを固定したいとき(例: 192.168.0.10)。空なら自動で探す")]
        public string hostOverride = "";
        [Tooltip("覚えておく曲の数(古いものからQRが無効になる。ファイルは消さない)")]
        [Range(1, 500)] public int maxSongs = 50;

        [Header("インターネット(トンネル)")]
        [Tooltip("cloudflared.exe の場所。空なら ゲームの exe と同じフォルダ → (エディタでは)Assets/EmotionComposer/Tools~ の順に探す")]
        public string cloudflaredPath = "";
        [Tooltip("つなぎ方。auto(おすすめ)/ http2 / quic。学校などでつながらないときは http2 を試す")]
        public string tunnelProtocol = "auto";
        [Tooltip("つながらないとき、トンネルを作り直す間隔の最大(秒)。短すぎると Cloudflare に一時的に断られる(429)")]
        public float tunnelRetryMaxSeconds = 300f;
        [Tooltip("曲ができてから、インターネットにつながるのを待つ最長の秒数")]
        [Range(10f, 180f)] public float tunnelWaitSeconds = 60f;
        [TextArea] public string tunnelConnectingText = "インターネットに接続中…";
        [TextArea] public string tunnelHint = "モバイル通信のままで受け取れます\n(数MBのデータ通信をします)";
        [TextArea] public string tunnelFailedMessage = "インターネットにつながらないため、スマホに渡せません";

        [Header("QRコード")]
        public QrEcc errorCorrection = QrEcc.Medium;
        [Tooltip("QRコードのまわりの余白(モジュール数。規格では4以上)")]
        [Range(2, 8)] public int quietZone = 4;

        [Header("ゲーム画面の文言")]
        [Tooltip("QRカードの上に出す文(空なら出さない)")]
        [TextArea] public string qrTopNote = "このQRコードは展示中のみ使えます\nその場で曲を保存してください";
        [TextArea] public string qrCaption = "スマホのカメラで読み取ると\n曲を保存できます";
        [Tooltip("QRコードを作っている間に出す文字({0} に進み具合 0〜100 が入る)")]
        public string preparingText = "QRコードを準備中…\n{0}%";
        [Tooltip("QRコードの下に出す案内(例: Wi-Fi「○○」につないでから読み取ってください)。空なら出さない")]
        [TextArea] public string networkHint = "このPCと同じWi-Fiにつないで読み取ってください";
        [TextArea] public string unavailableMessage = "スマホへの受け渡しが使えません(ネットワークを確認してください)";

        [Header("スマホに表示するページ")]
        public string pageTitle = "あなただけの曲";
        public string pageSubtitle = "ゲームで作った曲です";
        [Tooltip("エンディング付きの1曲を保存するボタン")]
        [TextArea] public string fullLabel = "曲を保存する";
        [Tooltip("つなぎ目のないループを保存するボタン")]
        [TextArea] public string loopLabel = "ループ版を保存する\n(BGM向け)";
        [TextArea(3, 6)]
        public string pageNote = "ループ版は、くり返し再生するとつなぎ目なく続きます。\niPhone:保存した曲は「ファイル」アプリの「ダウンロード」に入ります。\nAndroid:「ダウンロード」フォルダに入ります。";
        [TextArea] public string notFoundMessage = "曲が見つかりませんでした。もう一度QRコードを読み取ってください。";
        [Tooltip("曲を試しに聴くプレーヤーを出す")]
        public bool showPlayer = true;

        [Header("スマホのページの見た目(右上の ⋮ →「スマホのページをブラウザで確認」で見られる)")]
        [Tooltip("見出しの上に出す絵(キャラクターやロゴなど)。Art/UI に page_header.png を置くと自動で入る")]
        public Sprite pageHeaderImage;
        [Tooltip("見出しの上の絵の幅(スマホの画面幅に対する %)")]
        [Range(10, 100)] public int pageHeaderWidth = 70;
        [Tooltip("背景の絵(縦長がおすすめ。例: 1080x1920)。Art/UI に page_bg.png を置くと自動で入る。空なら下の2色のグラデーション")]
        public Sprite pageBackgroundImage;
        public Color pageBackgroundTop = new Color32(0x1b, 0x1e, 0x3a, 0xff);
        public Color pageBackgroundBottom = new Color32(0x3a, 0x2a, 0x55, 0xff);
        public Color pageTextColor = new Color32(0xf4, 0xf2, 0xff, 0xff);
        [Range(14, 60)] public int pageTitleSize = 26;
        [Tooltip("見出しの下の文の大きさ(px)")]
        [Range(8, 40)] public int pageSubtitleSize = 16;
        [Tooltip("1つ目のボタン(曲を保存する)の文字の大きさ(px)")]
        [Range(8, 40)] public int pageButtonFontSize = 19;
        [Tooltip("2つ目のボタン(ループ版)の文字の大きさ(px)")]
        [Range(8, 40)] public int pageSubButtonFontSize = 19;
        [Tooltip("いちばん下の注意書きの大きさ(px)")]
        [Range(8, 30)] public int pageNoteSize = 13;

        [Header("スマホのページのフォント")]
        [Tooltip("ページの文字に使うフォント(.ttf / .otf)。空ならスマホのフォント。\n日本語フォントはファイルが大きい(数MB〜20MB)ので、開くのに時間とデータ通信がかかる。表示はすぐ出て、フォントが届いたら切り替わる")]
        public Font pageFont;
        [Tooltip("フォントを使う範囲")]
        public PageFontScope pageFontScope = PageFontScope.All;
        [HideInInspector] public string pageFontFile = ""; // StreamingAssets 内のフォントのコピー(自動)

        [Header("スマホのページの文字の位置(px。+X で右、+Y で上。まわりの並びは変わらない)")]
        [Tooltip("見出しの上の絵(page_header)の位置")]
        public Vector2 pageHeaderOffset = Vector2.zero;
        [Tooltip("見出しの上の絵と見出しの間(px)。マイナスにすると近づく・重なる(下の文字やボタンも一緒に上下する)")]
        [Range(-300, 200)] public int pageHeaderSpacing = 16;
        public Vector2 pageTitleOffset = Vector2.zero;
        public Vector2 pageSubtitleOffset = Vector2.zero;
        [Tooltip("1つ目のボタンの中の文字の位置")]
        public Vector2 pageButtonLabelOffset = Vector2.zero;
        [Tooltip("2つ目のボタンの中の文字の位置")]
        public Vector2 pageSubButtonLabelOffset = Vector2.zero;
        public Vector2 pageNoteOffset = Vector2.zero;
        [Tooltip("1つ目のボタン(曲を保存する)の色と文字の色")]
        public Color pageButtonColor = new Color32(0xff, 0xd3, 0x6e, 0xff);
        public Color pageButtonTextColor = new Color32(0x1b, 0x1e, 0x3a, 0xff);
        [Tooltip("1つ目のボタン(曲を保存する)の絵。Art/UI に page_btn.png を置くと自動で入る。空なら下の色のボタン")]
        public Sprite pageButtonImage;
        [Tooltip("2つ目のボタン(ループ版)の絵。Art/UI に page_btn_sub.png を置くと自動で入る")]
        public Sprite pageSubButtonImage;
        [Tooltip("1つ目のボタンの幅(スマホの画面幅に対する %)。絵のボタンは、高さも縦横比のまま変わる")]
        [Range(20, 100)] public int pageButtonWidth = 100;
        [Tooltip("2つ目のボタンの幅(%)")]
        [Range(20, 100)] public int pageSubButtonWidth = 100;
        [Tooltip("色のボタン(絵なし)の、文字の上下の余白(px)。大きいほどボタンが太くなる")]
        [Range(0, 60)] public int pageButtonPadding = 18;
        [Range(0, 60)] public int pageSubButtonPadding = 18;
        [Tooltip("ボタンの絵の上にも文字を出す(絵の中に文字を描いたときは OFF)")]
        public bool pageButtonShowLabel = true;
        [Tooltip("2つ目のボタン(ループ版)の色と文字の色")]
        public Color pageSubButtonColor = new Color(1f, 1f, 1f, 0.14f);
        public Color pageSubButtonTextColor = new Color32(0xf4, 0xf2, 0xff, 0xff);

        /// <summary>QRコードの下に出す案内(渡し方で変わる)</summary>
        public string CurrentHint => mode == ShareMode.InternetTunnel ? tunnelHint : networkHint;

        public SharePageText ToPageText() => new SharePageText
        {
            Title = pageTitle,
            Subtitle = pageSubtitle,
            DownloadLabel = fullLabel,
            LoopLabel = loopLabel,
            Note = pageNote,
            NotFound = notFoundMessage,
            ShowPlayer = showPlayer,
            BackgroundTop = Css(pageBackgroundTop),
            BackgroundBottom = Css(pageBackgroundBottom),
            TextColor = Css(pageTextColor),
            TitleSize = pageTitleSize,
            SubtitleSize = pageSubtitleSize,
            ButtonFontSize = pageButtonFontSize,
            SubButtonFontSize = pageSubButtonFontSize,
            NoteSize = pageNoteSize,
            TitleOffsetX = pageTitleOffset.x, TitleOffsetY = pageTitleOffset.y,
            SubtitleOffsetX = pageSubtitleOffset.x, SubtitleOffsetY = pageSubtitleOffset.y,
            ButtonLabelOffsetX = pageButtonLabelOffset.x, ButtonLabelOffsetY = pageButtonLabelOffset.y,
            SubButtonLabelOffsetX = pageSubButtonLabelOffset.x, SubButtonLabelOffsetY = pageSubButtonLabelOffset.y,
            NoteOffsetX = pageNoteOffset.x, NoteOffsetY = pageNoteOffset.y,
            HeaderOffsetX = pageHeaderOffset.x, HeaderOffsetY = pageHeaderOffset.y,
            HeaderSpacing = pageHeaderSpacing,
            ButtonColor = Css(pageButtonColor),
            ButtonTextColor = Css(pageButtonTextColor),
            SubButtonColor = Css(pageSubButtonColor),
            SubButtonTextColor = Css(pageSubButtonTextColor),
            HeaderImage = Png(pageHeaderImage, ref _headerCacheFor, ref _headerCache),
            HeaderImageWidth = pageHeaderWidth,
            BackgroundImage = Png(pageBackgroundImage, ref _bgCacheFor, ref _bgCache),
            EdgeTopColor = EdgeColor(true),
            EdgeBottomColor = EdgeColor(false),
            ButtonImage = Png(pageButtonImage, ref _btnCacheFor, ref _btnCache),
            ButtonImageWidth = pageButtonImage != null ? Mathf.RoundToInt(pageButtonImage.textureRect.width) : 0,
            ButtonImageHeight = pageButtonImage != null ? Mathf.RoundToInt(pageButtonImage.textureRect.height) : 0,
            SubButtonImage = Png(pageSubButtonImage, ref _btn2CacheFor, ref _btn2Cache),
            SubButtonImageWidth = pageSubButtonImage != null ? Mathf.RoundToInt(pageSubButtonImage.textureRect.width) : 0,
            SubButtonImageHeight = pageSubButtonImage != null ? Mathf.RoundToInt(pageSubButtonImage.textureRect.height) : 0,
            ShowLabelOnButtonImage = pageButtonShowLabel,
            ButtonWidth = pageButtonWidth,
            SubButtonWidth = pageSubButtonWidth,
            ButtonPadding = pageButtonPadding,
            SubButtonPadding = pageSubButtonPadding,
            FontData = LoadFont(),
            FontMime = pageFontFile != null && pageFontFile.EndsWith(".otf", System.StringComparison.OrdinalIgnoreCase) ? "font/otf" : "font/ttf",
            FontScope = (int)pageFontScope,
        };

        [System.NonSerialized] private string _fontCacheFor;
        [System.NonSerialized] private byte[] _fontCache;

        /// <summary>StreamingAssets にコピーしたフォントのファイルを読む(ビルドしたゲームでも読めるように)</summary>
        private byte[] LoadFont()
        {
            if (pageFont == null || string.IsNullOrEmpty(pageFontFile)) return null;
            if (_fontCacheFor == pageFontFile && _fontCache != null) return _fontCache;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, pageFontFile);
                if (!System.IO.File.Exists(path)) { Debug.LogWarning("[Share] ページのフォントが見つかりません: " + path); return null; }
                _fontCache = System.IO.File.ReadAllBytes(path);
                _fontCacheFor = pageFontFile;
                Debug.Log($"[Share] ページのフォント {pageFontFile} を使います({_fontCache.Length / 1024 / 1024f:0.0}MB)");
                return _fontCache;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[Share] ページのフォントを読めませんでした: " + ex.Message);
                return null;
            }
        }

        private static string Css(Color c)
        {
            var c32 = (Color32)c;
            return $"rgba({c32.r},{c32.g},{c32.b},{(c.a).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)})";
        }

        // 絵を PNG にしたもの(同じ絵なら作り直さない)
        [System.NonSerialized] private Sprite _headerCacheFor, _bgCacheFor;
        [System.NonSerialized] private byte[] _headerCache, _bgCache;
        [System.NonSerialized] private Sprite _btnCacheFor, _btn2CacheFor;
        [System.NonSerialized] private byte[] _btnCache, _btn2Cache;

        [System.NonSerialized] private Sprite _edgeFor;
        [System.NonSerialized] private string _edgeTop, _edgeBottom;

        /// <summary>背景の絵の上端・下端の平均の色(絵がなければ null)</summary>
        private string EdgeColor(bool top)
        {
            if (pageBackgroundImage == null || _bgCache == null) return null;
            if (_edgeFor != pageBackgroundImage)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!tex.LoadImage(_bgCache)) return null;
                    _edgeTop = Css(RowAverage(tex, tex.height - 1));    // Texture2D は下が 0
                    _edgeBottom = Css(RowAverage(tex, 0));
                    _edgeFor = pageBackgroundImage;
                }
                finally
                {
                    if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex);
                }
            }
            return top ? _edgeTop : _edgeBottom;
        }

        /// <summary>
        /// 端から数ピクセル内側の、ほぼ不透明な点だけの平均の色。
        /// (書き出した絵の端に、透明やうっすら色の付いた1列が入っていることがあるため、端そのものは使わない)
        /// </summary>
        private static Color RowAverage(Texture2D tex, int edgeY)
        {
            int dir = edgeY == 0 ? 1 : -1;
            Color sum = Color.clear;
            float n = 0f;
            for (int k = 3; k <= 12; k++)
            {
                int y = Mathf.Clamp(edgeY + dir * k, 0, tex.height - 1);
                foreach (var c in tex.GetPixels(0, y, tex.width, 1))
                {
                    if (c.a < 0.9f) continue;
                    sum += c;
                    n += 1f;
                }
            }
            if (n < 1f) return new Color(0.5f, 0.5f, 0.5f, 1f);
            sum /= n;
            sum.a = 1f;
            return sum;
        }

        /// <summary>スプライトを PNG のバイト列にする(Read/Write 設定が無い画像でも使えるよう、一度描き写して読む)</summary>
        private static byte[] Png(Sprite sprite, ref Sprite cacheFor, ref byte[] cache)
        {
            if (sprite == null) { cacheFor = null; cache = null; return null; }
            if (cacheFor == sprite && cache != null) return cache;
            Rect r = sprite.textureRect;
            var src = sprite.texture;
            int w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
                tex.Apply();
                cache = tex.EncodeToPNG();
                if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex);
                cacheFor = sprite;
                return cache;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            // フォントを入れたら、ビルドしたゲームでも読めるよう StreamingAssets にコピーしておく
            var font = pageFont;
            UnityEditor.EditorApplication.delayCall += () => SyncPageFont(font);
#endif
            // 絵を変えたら作り直す
            _headerCacheFor = null;
            _bgCacheFor = null;
            _btnCacheFor = null;
            _btn2CacheFor = null;
            _edgeFor = null;
        }

#if UNITY_EDITOR
        private void SyncPageFont(Font font)
        {
            if (this == null) return;
            if (font == null)
            {
                if (!string.IsNullOrEmpty(pageFontFile)) { pageFontFile = ""; UnityEditor.EditorUtility.SetDirty(this); }
                return;
            }
            string src = UnityEditor.AssetDatabase.GetAssetPath(font);
            if (string.IsNullOrEmpty(src)) return;
            string ext = System.IO.Path.GetExtension(src).ToLowerInvariant();
            if (ext != ".ttf" && ext != ".otf")
            {
                Debug.LogWarning("[Share] ページのフォントは .ttf か .otf のファイルを入れてください: " + src);
                return;
            }
            string rel = "SharePage/page_font" + ext;
            string dest = System.IO.Path.Combine(Application.streamingAssetsPath, rel);
            try
            {
                var si = new System.IO.FileInfo(src);
                var di = new System.IO.FileInfo(dest);
                if (!di.Exists || di.Length != si.Length || di.LastWriteTimeUtc < si.LastWriteTimeUtc)
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest));
                    // 前に入れた別の拡張子のコピーは消す
                    foreach (var old in new[] { "page_font.ttf", "page_font.otf" })
                    {
                        string op = System.IO.Path.Combine(Application.streamingAssetsPath, "SharePage", old);
                        if (op != dest && System.IO.File.Exists(op)) System.IO.File.Delete(op);
                    }
                    System.IO.File.Copy(src, dest, true);
                    Debug.Log($"[Share] ページのフォントをコピーしました: {rel}({si.Length / 1024 / 1024f:0.0}MB)");
                    _fontCacheFor = null;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[Share] ページのフォントをコピーできませんでした: " + ex.Message);
                return;
            }
            if (pageFontFile != rel) { pageFontFile = rel; UnityEditor.EditorUtility.SetDirty(this); }
        }

        /// <summary>Inspector 右上の ⋮ から、スマホのページの見た目をブラウザで確認する(曲なし)</summary>
        [ContextMenu("スマホのページをブラウザで確認")]
        private void PreviewPage()
        {
            string html = SongShareServer.BuildPreviewHtml(ToPageText(), true);
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "emotioncomposer_share_preview.html");
            System.IO.File.WriteAllText(path, html, new System.Text.UTF8Encoding(false));
            Application.OpenURL("file:///" + path.Replace('\\', '/'));
        }
#endif
    }
}
