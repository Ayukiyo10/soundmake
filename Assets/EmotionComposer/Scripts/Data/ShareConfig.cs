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
        [Tooltip("曲ができてから、インターネットにつながるのを待つ最長の秒数")]
        [Range(10f, 180f)] public float tunnelWaitSeconds = 60f;
        [TextArea] public string tunnelConnectingText = "インターネットに接続中…";
        [TextArea] public string tunnelHint = "モバイル通信のままで受け取れます(数MBのデータ通信をします)";
        [TextArea] public string tunnelFailedMessage = "インターネットにつながらないため、スマホに渡せません";

        [Header("QRコード")]
        public QrEcc errorCorrection = QrEcc.Medium;
        [Tooltip("QRコードのまわりの余白(モジュール数。規格では4以上)")]
        [Range(2, 8)] public int quietZone = 4;

        [Header("ゲーム画面の文言")]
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
        public string fullLabel = "曲を保存する";
        [Tooltip("つなぎ目のないループを保存するボタン")]
        public string loopLabel = "ループ版を保存する(BGM向け)";
        [TextArea(3, 6)]
        public string pageNote = "ループ版は、くり返し再生するとつなぎ目なく続きます。\niPhone:保存した曲は「ファイル」アプリの「ダウンロード」に入ります。\nAndroid:「ダウンロード」フォルダに入ります。";
        [TextArea] public string notFoundMessage = "曲が見つかりませんでした。もう一度QRコードを読み取ってください。";

        /// <summary>QRコードの下に出す案内(渡し方で変わる)</summary>
        public string CurrentHint => mode == ShareMode.InternetTunnel ? tunnelHint : networkHint;

        public SharePageText ToPageText() => new SharePageText
        {
            Title = pageTitle,
            Subtitle = pageSubtitle,
            DownloadLabel = fullLabel,
            Note = pageNote,
            NotFound = notFoundMessage,
        };
    }
}
