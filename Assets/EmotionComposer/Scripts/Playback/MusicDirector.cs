using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// ゲームの進行と音楽をつなぐ。
    /// ・質問が始まったら再生開始(最初は無音)
    /// ・回答するたびに、途中経過の感情から曲を作り直し、次の小節の頭で切り替える
    /// ・回答するたびに層を1つ増やす
    /// ・作曲演出〜結果では全層
    /// ・タイトルに戻ったらフェードアウト
    /// </summary>
    public sealed class MusicDirector : MonoBehaviour, IGameView
    {
        [SerializeField] private MusicSequencer sequencer;
        [SerializeField] private ComposerConfig composerConfig;
        [SerializeField] private MusicConfig musicConfig;

        private readonly MusicComposer _composer = new MusicComposer();
        private EmotionState _state = EmotionState.Neutral(0.5f);
        private ulong _keySeed;
        private ulong _seed;
        private int _keyRoot = -1; // 会話の読み方で決めた主音(-1 なら最初の回答で決める)
        private bool _active;
        private GameEvents _events;
        private bool _songPlaying;

        /// <summary>今の曲の設計図(結果画面やWAV保存で使う)</summary>
        public SongPlan CurrentPlan { get; private set; }

        public void Bind(GameEvents events, GameConfig config)
        {
            events.ScreenChanged += OnScreenChanged;
            events.LayerCountChanged += OnLayerCountChanged;
            events.SeedsUpdated += OnSeedsUpdated;
            events.ReadingMeasured += OnReadingMeasured;
            events.EmotionUpdated += OnEmotionUpdated;
            events.SongPlayRequested += OnSongPlayRequested;
            events.SongStopRequested += OnSongStopRequested;
            sequencer.PlaybackFinished += OnPlaybackFinished;
            _events = events;
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.LayerCountChanged -= OnLayerCountChanged;
            events.SeedsUpdated -= OnSeedsUpdated;
            events.ReadingMeasured -= OnReadingMeasured;
            events.EmotionUpdated -= OnEmotionUpdated;
            events.SongPlayRequested -= OnSongPlayRequested;
            events.SongStopRequested -= OnSongStopRequested;
            if (sequencer != null) sequencer.PlaybackFinished -= OnPlaybackFinished;
        }

        private bool PlayWhileAnswering => musicConfig == null || musicConfig.playWhileAnswering;

        private void OnScreenChanged(GameScreen screen)
        {
            switch (screen)
            {
                case GameScreen.Title:
                    _active = false;
                    _keyRoot = -1;
                    sequencer.Stop();
                    SetSongPlaying(false);
                    break;
                case GameScreen.Question:
                    if (!_active)
                    {
                        _active = true;
                        CurrentPlan = Compose();
                        if (PlayWhileAnswering)
                        {
                            sequencer.SetLayerCount(0);
                            sequencer.Play(CurrentPlan);
                        }
                    }
                    break;
                case GameScreen.Composing:
                    // 曲ができあがるまでは静かにして、結果画面でプレイヤーに再生してもらう
                    if (musicConfig != null && musicConfig.keepPlayingDuringCompose) sequencer.SetLayerCount(SongPlan.LayerCount);
                    else sequencer.Stop();
                    break;
                case GameScreen.Result:
                    if (musicConfig != null && musicConfig.autoPlayResult) OnSongPlayRequested();
                    break;
            }
        }

        private void OnSeedsUpdated(ulong keySeed, ulong seed)
        {
            _keySeed = keySeed;
            _seed = seed;
        }

        private static readonly string[] NoteNames = { "C", "C#", "D", "E♭", "E", "F", "F#", "G", "A♭", "A", "B♭", "B" };

        /// <summary>会話の読み方から、このプレイの曲のキーを決める</summary>
        private void OnReadingMeasured(ReadingRecord r)
        {
            var cfg = composerConfig != null ? composerConfig.settings : null;
            float score = ReadingPace.Score(r.seconds, r.chars, r.skipped, cfg);
            _keyRoot = ReadingPace.KeyFor(score, cfg);
            if (Application.isEditor || Debug.isDebugBuild)
            {
                string key = _keyRoot >= 0 ? NoteNames[_keyRoot % 12] : "最初の回答で決める";
                Debug.Log($"[Music] 会話の読み方 {(score < 0f ? "測れず" : score.ToString("0.00"))}" +
                          $"(0=せっかち 1=じっくり、{r.seconds.Count}画面{(r.skipped ? "・スキップ" : "")}) → キー {key}");
            }
        }

        private void OnEmotionUpdated(EmotionState state)
        {
            _state = state;
            if (!_active) return;
            CurrentPlan = Compose();
            if (PlayWhileAnswering) sequencer.QueuePlan(CurrentPlan); // 次の小節の頭で切り替わる
        }

        private void OnLayerCountChanged(int count)
        {
            if (PlayWhileAnswering) sequencer.SetLayerCount(count);
        }

        // ---- 完成した曲の再生(結果画面) ----

        private void OnSongPlayRequested()
        {
            if (CurrentPlan == null) return;
            bool loop = musicConfig == null || musicConfig.resultLoop;
            int bars = loop ? 0 : (musicConfig != null ? musicConfig.resultSongBars : 20);
            sequencer.PlaySong(CurrentPlan, musicConfig != null ? musicConfig.songForm : null, bars);
            SetSongPlaying(true);
        }

        /// <summary>
        /// 停止:すぐには切らず、その小節の終わりで主和音を鳴らして締めくくる。
        /// 締めくくりの途中でもう一度押されたら、フェードアウトしてすぐ止める。
        /// </summary>
        private void OnSongStopRequested()
        {
            if (sequencer.IsPlaying && !sequencer.IsEnding)
            {
                sequencer.RequestEnding(); // 鳴り終わると PlaybackFinished で停止表示に戻る
                return;
            }
            sequencer.Stop();
            SetSongPlaying(false);
        }

        private void OnPlaybackFinished() => SetSongPlaying(false);

        private void SetSongPlaying(bool playing)
        {
            if (_songPlaying == playing) return;
            _songPlaying = playing;
            _events?.RaiseSongPlaybackChanged(playing);
        }

        private SongPlan Compose()
        {
            var plan = _composer.Compose(_state, _keySeed, _seed,
                composerConfig != null ? composerConfig.settings : null,
                composerConfig != null ? composerConfig.materials : null, _keyRoot);
            if (composerConfig != null && composerConfig.logPlans && (Application.isEditor || Debug.isDebugBuild))
            {
                Debug.Log($"[Music] n={_state.AnswerCount} {plan.description}");
            }
            return plan;
        }
    }
}
