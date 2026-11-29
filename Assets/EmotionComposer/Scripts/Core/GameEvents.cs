using System;
using EmotionComposer.Data;
using EmotionComposer.Emotion;

namespace EmotionComposer.Core
{
    /// <summary>画面の種類。複数画面で表示する要素のためにフラグにしている。</summary>
    [Flags]
    public enum GameScreen
    {
        None = 0,
        Title = 1 << 0,
        Question = 1 << 1,
        Composing = 1 << 2,
        Result = 1 << 3,
        /// <summary>質問の前の、キャラクターの説明</summary>
        Intro = 1 << 4,
    }

    /// <summary>質問表示時に流す情報。</summary>
    public readonly struct QuestionContext
    {
        public readonly int Index;
        public readonly int Total;
        public readonly QuestionDatabase.QuestionEntry Entry;
        public readonly QuestionDatabase.AxisInfo AxisInfo;

        public QuestionContext(int index, int total, QuestionDatabase.QuestionEntry entry, QuestionDatabase.AxisInfo axisInfo)
        {
            Index = index;
            Total = total;
            Entry = entry;
            AxisInfo = axisInfo;
        }

        public SamAxis Axis => Entry.axis;
    }

    /// <summary>選択・決定の演出に必要な情報。</summary>
    public readonly struct SelectionFx
    {
        public readonly SamAxis Axis;
        /// <summary>選んだ値(1〜9)</summary>
        public readonly int Value;
        /// <summary>選んだピクトグラムのワールド座標</summary>
        public readonly UnityEngine.Vector3 WorldPosition;
        /// <summary>true=決定、false=選択</summary>
        public readonly bool Confirmed;

        public SelectionFx(SamAxis axis, int value, UnityEngine.Vector3 worldPosition, bool confirmed)
        {
            Axis = axis;
            Value = value;
            WorldPosition = worldPosition;
            Confirmed = confirmed;
        }
    }

    /// <summary>完成した曲のWAVファイル(エンディング付き と ループ)</summary>
    public sealed class SongFiles
    {
        public string FullPath;
        public float FullSeconds;
        public string LoopPath;
        public float LoopSeconds;
        public int LoopBars;
    }

    /// <summary>
    /// クラス間をつなぐイベントハブ。
    /// 各クラスはお互いを直接参照せず、ここにイベントを流す/購読する。
    /// </summary>
    public sealed class GameEvents
    {
        // ---- 状態の通知(GameFlowController → 各View/システム) ----
        public event Action<GameScreen> ScreenChanged;
        public event Action<QuestionContext> QuestionPresented;
        /// <summary>選択中の値が変わった(1〜9、未選択は0)</summary>
        public event Action<SamAxis, int> SelectionChanged;
        public event Action<AnswerRecord> AnswerConfirmed;
        public event Action<EmotionState> EmotionUpdated;
        /// <summary>
        /// 作曲用のシードが変わった(keySeed: 最初の回答から決まるキー用、seed: 全回答から決まる素材用)。
        /// EmotionUpdated の直前に流れる。
        /// </summary>
        public event Action<ulong, ulong> SeedsUpdated;
        /// <summary>曲の層の数が変わった</summary>
        public event Action<int> LayerCountChanged;
        /// <summary>選択・決定の演出(SamInputView → EffectController)</summary>
        public event Action<SelectionFx> SelectionEffect;
        /// <summary>作曲演出の進み具合(0〜1)</summary>
        public event Action<float> ComposeProgress;

        // ---- 操作の要求(View → GameFlowController) ----
        public event Action StartRequested;
        /// <summary>キャラクターの説明を終えて質問に進みたい(最後の台詞・スキップ)</summary>
        public event Action IntroFinishRequested;
        /// <summary>会話の読み方を測り終えた(質問に進む直前)</summary>
        public event Action<ReadingRecord> ReadingMeasured;
        /// <summary>「曲が気持ちに合っているか」に答えた(1=まったく合わない 〜 5=とても合う)</summary>
        public event Action<int> FitRated;
        /// <summary>完成した曲を再生/停止したい(結果画面のボタン)</summary>
        public event Action SongPlayRequested;
        public event Action SongStopRequested;
        /// <summary>完成した曲の再生状態が変わった(true=再生中)</summary>
        public event Action<bool> SongPlaybackChanged;
        /// <summary>スマホに渡す曲のファイルを作っている途中(0〜1)</summary>
        public event Action<float> SongPrepareProgress;
        /// <summary>スマホに渡す曲のファイルができた</summary>
        public event Action<SongFiles> SongFilesReady;
        /// <summary>スマホで受け取れるようになった(QRコードにするURL)</summary>
        public event Action<string> SongShareReady;
        /// <summary>スマホへの受け渡しができなかった(表示するメッセージ)</summary>
        public event Action<string> SongShareFailed;
        /// <summary>QRコードを出す前の状態の案内(「インターネットに接続中…」など)</summary>
        public event Action<string> SongShareStatus;
        public event Action<int> ConfirmRequested;
        public event Action RestartRequested;

        public void RaiseScreenChanged(GameScreen s) => ScreenChanged?.Invoke(s);
        public void RaiseQuestionPresented(QuestionContext c) => QuestionPresented?.Invoke(c);
        public void RaiseSelectionChanged(SamAxis axis, int value) => SelectionChanged?.Invoke(axis, value);
        public void RaiseAnswerConfirmed(AnswerRecord r) => AnswerConfirmed?.Invoke(r);
        public void RaiseEmotionUpdated(EmotionState s) => EmotionUpdated?.Invoke(s);
        public void RaiseSeedsUpdated(ulong keySeed, ulong seed) => SeedsUpdated?.Invoke(keySeed, seed);
        public void RaiseLayerCountChanged(int n) => LayerCountChanged?.Invoke(n);
        public void RaiseComposeProgress(float t) => ComposeProgress?.Invoke(t);
        public void RaiseSelectionEffect(SelectionFx fx) => SelectionEffect?.Invoke(fx);

        public void RequestStart() => StartRequested?.Invoke();
        public void RequestIntroFinish() => IntroFinishRequested?.Invoke();

        /// <summary>
        /// 回答の演出(音符が飛ぶなど)が動いている数。最後の質問のあと、これが 0 になるまで作曲の画面へ進むのを待つ。
        /// </summary>
        public int BusyEffects { get; private set; }
        public void AddBusyEffects(int delta) => BusyEffects = System.Math.Max(0, BusyEffects + delta);
        public void RaiseReadingMeasured(ReadingRecord record) => ReadingMeasured?.Invoke(record);
        public void RaiseFitRated(int rating) => FitRated?.Invoke(rating);
        public void RequestSongPlay() => SongPlayRequested?.Invoke();
        public void RequestSongStop() => SongStopRequested?.Invoke();
        public void RaiseSongPlaybackChanged(bool playing) => SongPlaybackChanged?.Invoke(playing);
        public void RaiseSongPrepareProgress(float t) => SongPrepareProgress?.Invoke(t);
        public void RaiseSongFilesReady(SongFiles files) => SongFilesReady?.Invoke(files);
        public void RaiseSongShareReady(string url) => SongShareReady?.Invoke(url);
        public void RaiseSongShareFailed(string message) => SongShareFailed?.Invoke(message);
        public void RaiseSongShareStatus(string message) => SongShareStatus?.Invoke(message);
        public void RequestConfirm(int value) => ConfirmRequested?.Invoke(value);
        public void RequestRestart() => RestartRequested?.Invoke();
    }

    /// <summary>効果音を鳴らす側(実装は音楽側。演出側はこのインターフェースだけを知る)</summary>
    public interface ISfxPlayer
    {
        /// <summary>
        /// 今の曲のキー・スケールで、degree(スケール度数)から3度ずつ積んだ音を noteCount 個、spacing 秒間隔で鳴らす。
        /// strong=true で輪郭のはっきりした音色、false でやわらかい音色。
        /// </summary>
        void PlayChime(int degree, int noteCount, float velocity, bool strong, float spacingSeconds);
    }

    /// <summary>GameEvents を受け取って動く要素(View・音楽・演出など)が実装する。</summary>
    public interface IGameView
    {
        void Bind(GameEvents events, GameConfig config);
        void Unbind(GameEvents events);
    }

    /// <summary>会話の読み方の記録(1画面ごとの、表示されてから次へ進むまでの秒数と文字数)</summary>
    public sealed class ReadingRecord
    {
        public readonly System.Collections.Generic.List<float> seconds = new System.Collections.Generic.List<float>();
        public readonly System.Collections.Generic.List<int> chars = new System.Collections.Generic.List<int>();
        /// <summary>スキップボタンで飛ばしたか</summary>
        public bool skipped;
    }
}
