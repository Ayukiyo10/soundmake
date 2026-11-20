using EmotionComposer.Music.Composition;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>再生まわりの調整値。</summary>
    [CreateAssetMenu(fileName = "MusicConfig", menuName = "EmotionComposer/Music Config")]
    public sealed class MusicConfig : ScriptableObject
    {
        [Header("全体")]
        [Tooltip("全体の音量。層ごとの音量(layerVolumes)を整えたぶん小さくなるので 1 より大きくしている。大きすぎると音割れ防止がかかる")]
        [Range(0f, 2f)] public float masterVolume = 1.6f;
        [Tooltip("同時に鳴らせる音の数")]
        [Range(16, 128)] public int voiceCount = 64;

        [Header("スケジューリング")]
        [Tooltip("何秒先まで発音を予約しておくか。小さいと遅延が減るが、処理落ちで音が途切れやすい")]
        [Range(0.05f, 0.5f)] public float lookaheadSeconds = 0.2f;
        [Tooltip("再生開始までの待ち(秒)")]
        [Range(0.05f, 1f)] public float startDelaySeconds = 0.15f;
        [Tooltip("新しい層が入るタイミング(16分音符いくつ単位で揃えるか。4=拍の頭、16=小節の頭)")]
        public int layerEntryQuantizeSteps = 4;
        [Tooltip("停止時のフェードアウト(秒)")]
        [Range(0f, 5f)] public float stopFadeSeconds = 1.2f;

        [Header("回答中・作曲演出中の音楽")]
        [Tooltip("回答するたびに楽器が増えていく音楽を、回答中に流すか")]
        public bool playWhileAnswering = true;
        [Tooltip("作曲演出の間も音楽を流し続けるか(false ならフェードアウトして、結果画面で再生を待つ)")]
        public bool keepPlayingDuringCompose = false;

        [Header("完成した曲の再生(結果画面)")]
        [Tooltip("結果画面に入ったら自動で再生するか(false ならプレイヤーが再生ボタンを押す)")]
        public bool autoPlayResult = false;
        [Tooltip("true: 停止を押すまで本編をループする / false: resultSongBars 小節で終わる1曲として鳴らす")]
        public bool resultLoop = true;
        [Tooltip("1曲として鳴らすとき・「エンディング付き」で保存するときの長さ(小節、イントロを含む)")]
        [Range(4, 64)] public int resultSongBars = 20;
        [Tooltip("曲の構成(イントロの長さ・イントロの楽器の数・周回ごとの変化)")]
        public SongFormSettings songForm = new SongFormSettings();

        [Header("スマホに渡す曲のファイル(WAV)")]
        [Tooltip("曲ファイルのサンプルレート")]
        public int exportSampleRate = 48000;
        [Tooltip("曲ファイルを置くフォルダ名(一時フォルダ Application.temporaryCachePath の下)")]
        public string exportFolderName = "Songs";
        [Tooltip("残しておく曲ファイルの数(1人につき2ファイル)。超えた分は古いものから消す")]
        [Range(2, 1000)] public int keepSongFiles = 100;
        [Tooltip("エンディングの和音が鳴り終わるまでの時間(秒)")]
        public float endingSeconds = 4f;

        [Header("層の音量(パッド, ベース, ドラム, メロディ, アルペジオ, ハイハット, 対旋律, 高音パッド, 仕上げ)")]
        [Tooltip("聴こえ方(K特性)で測り、メロディを基準に ドラム・ベースを下げ、対旋律・ハイハットを上げた値")]
        public float[] layerVolumes = { 0.68f, 0.48f, 0.41f, 1f, 1f, 1.4f, 1.4f, 0.8f, 0.9f };

        [Header("ディレイ(残響)")]
        [Tooltip("ディレイの長さ(拍)。0.75 = 付点8分")]
        public float delayBeats = 0.75f;
        [Range(0f, 0.95f)] public float delayFeedback = 0.35f;
        [Range(0f, 1f)] public float delayWet = 0.28f;

        public float GetLayerVolume(int layer) =>
            layerVolumes != null && layer >= 0 && layer < layerVolumes.Length ? layerVolumes[layer] : 1f;
    }
}
