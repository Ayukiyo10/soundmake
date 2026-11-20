using EmotionComposer.Data;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// SongPlan を AudioSettings.dspTime 基準で少し先まで予約して鳴らす。
    /// メインスレッドの処理落ちがあっても、予約済みの音はサンプル単位で正確に鳴る。
    /// ・Play(plan):最初から再生
    /// ・QueuePlan(plan):次の小節の頭で差し替え(テンポ・調・進行の切り替え)
    /// ・SetLayerCount(n):鳴らす層の数(拍の頭で増減)
    /// </summary>
    public sealed class MusicSequencer : MonoBehaviour
    {
        [SerializeField] private ProceduralSynth synth;
        [SerializeField] private MusicConfig config;

        private readonly Arranger _arranger = new Arranger();
        private readonly float[] _layerGains = new float[SongPlan.LayerCount];
        private readonly float[] _layerTargets = new float[SongPlan.LayerCount];
        private EngineSink _sink;

        private SongPlan _plan;
        private SongPlan _pendingPlan;
        private bool _playing;
        private bool _stopping;
        private double _nextStepDsp;
        private long _step;
        private float _fade = 1f;

        // 1曲として鳴らすとき(結果画面)の構成
        private bool _songMode;
        private long _endStep = -1;
        private SongFormSettings _form;
        private bool _ended;
        private double _finishDsp;

        /// <summary>1曲として鳴らした曲が最後まで鳴り終わった</summary>
        public event System.Action PlaybackFinished;

        public bool IsPlaying => _playing;
        /// <summary>締めくくり(エンディング)に向かっているか</summary>
        public bool IsEnding => _songMode && (_endStep >= 0 || _ended);
        /// <summary>フェードアウト中か</summary>
        public bool IsStopping => _stopping;
        public SongPlan CurrentPlan => _plan;
        /// <summary>曲の頭からの16分音符の通し番号(次に予約するもの)</summary>
        public long NextStep => _step;

        private sealed class EngineSink : INoteSink
        {
            public SynthEngine engine;
            public int dropped;
            public void Schedule(in NoteEvent e)
            {
                if (!engine.Schedule(e)) dropped++;
            }
        }

        public void Play(SongPlan plan)
        {
            if (synth == null || synth.Engine == null || plan == null) return;
            _sink ??= new EngineSink();
            _sink.engine = synth.Engine;
            synth.Engine.StopAll();

            _plan = plan;
            _pendingPlan = null;
            _step = 0;
            _nextStepDsp = AudioSettings.dspTime + config.startDelaySeconds;
            for (int i = 0; i < _layerGains.Length; i++) _layerGains[i] = 0f;
            ApplyDelay(plan);
            _fade = 1f;
            synth.Engine.MasterGain = config.masterVolume * PlanGain;
            _playing = true;
            _stopping = false;
            _songMode = false;
            _endStep = -1;
            _ended = false;
        }

        /// <summary>
        /// 完成した曲として頭から鳴らす。イントロ → 本編(周回ごとに楽器の組み合わせが変わる)。
        /// totalBars が 0 ならループし続け、RequestEnding() で締めくくる。
        /// totalBars が 1 以上なら、その小節数のあと主和音で締めくくって終わる。
        /// </summary>
        public void PlaySong(SongPlan plan, SongFormSettings form, int totalBars)
        {
            Play(plan);
            if (!_playing) return;
            _songMode = true;
            _form = form ?? new SongFormSettings();
            _endStep = totalBars > 0 ? (long)totalBars * SongPlan.StepsPerBar : -1;
            SetLayerMask(SongForm.LayerMaskForBar(0, _form, SongForm.SectionBars(plan)));
        }

        /// <summary>今の小節の終わりで主和音を鳴らして締めくくる(ループ再生の停止用)</summary>
        public void RequestEnding()
        {
            if (!_playing || !_songMode || _ended) return;
            long nextBar = (_step + SongPlan.StepsPerBar - 1) / SongPlan.StepsPerBar * SongPlan.StepsPerBar;
            if (_endStep < 0 || nextBar < _endStep) _endStep = nextBar;
        }

        /// <summary>層をビットで指定する(ビット i が立っている層を鳴らす)</summary>
        public void SetLayerMask(int mask)
        {
            for (int i = 0; i < _layerTargets.Length; i++)
                _layerTargets[i] = (mask & (1 << i)) != 0 ? config.GetLayerVolume(i) : 0f;
        }

        /// <summary>曲が止まっているときでも効果音が聞こえるよう、全体の音量を戻す</summary>
        public void EnsureAudible()
        {
            if (!_playing && synth != null && synth.Engine != null) synth.Engine.MasterGain = config.masterVolume;
        }

        /// <summary>次の小節の頭で plan に切り替える。</summary>
        public void QueuePlan(SongPlan plan)
        {
            if (!_playing) { Play(plan); return; }
            _pendingPlan = plan;
        }

        /// <summary>先頭から count 個の層を鳴らす(残りは止める)。</summary>
        public void SetLayerCount(int count)
        {
            for (int i = 0; i < _layerTargets.Length; i++)
            {
                _layerTargets[i] = i < count ? config.GetLayerVolume(i) : 0f;
            }
        }

        /// <summary>今の曲の音量補正(SongPlan.outputGain)</summary>
        private float PlanGain => _plan != null ? _plan.outputGain : 1f;

        /// <summary>フェードアウトして止める。</summary>
        public void Stop()
        {
            if (!_playing) return;
            _stopping = true;
        }

        private void ApplyDelay(SongPlan plan)
        {
            float beat = (float)(60.0 / plan.bpm);
            synth.Engine.SetDelay(beat * config.delayBeats, config.delayFeedback, config.delayWet);
        }

        private void Update()
        {
            if (!_playing || synth == null || synth.Engine == null) return;

            if (_stopping)
            {
                float speed = config.stopFadeSeconds > 0f ? Time.unscaledDeltaTime / config.stopFadeSeconds : 1f;
                _fade = Mathf.Max(0f, _fade - speed);
                synth.Engine.MasterGain = config.masterVolume * PlanGain * _fade;
                if (_fade <= 0f)
                {
                    synth.Engine.StopAll();
                    _playing = false;
                    _stopping = false;
                    _songMode = false;
                    return;
                }
            }
            else
            {
                synth.Engine.MasterGain = config.masterVolume * PlanGain;
            }

            double now = AudioSettings.dspTime;

            // エンディングまで予約し終えたら、鳴り終わるのを待って終了を知らせる
            if (_ended)
            {
                if (now >= _finishDsp)
                {
                    _playing = false;
                    _songMode = false;
                    _ended = false;
                    PlaybackFinished?.Invoke();
                }
                return;
            }

            // 大きく処理が止まって予約が遅れたら、今の時刻まで飛ばす(まとめて鳴るのを防ぐ)
            if (_nextStepDsp < now - 0.1)
            {
                double behind = now - _nextStepDsp;
                long skip = (long)(behind / _plan.StepSeconds) + 1;
                _nextStepDsp += skip * _plan.StepSeconds;
                _step += skip;
            }

            double horizon = now + config.lookaheadSeconds;
            double sr = synth.SampleRate;
            int quant = Mathf.Max(1, config.layerEntryQuantizeSteps);
            while (_nextStepDsp < horizon)
            {
                int stepInBar = (int)(_step % SongPlan.StepsPerBar);

                // 1曲として鳴らしているとき:最後の小節の次でエンディング
                if (_songMode && _endStep >= 0 && _step >= _endStep)
                {
                    double sps = _plan.StepSeconds * sr;
                    _arranger.ScheduleEnding(_plan, _nextStepDsp * sr, sps, (float)sr, _sink);
                    _finishDsp = _nextStepDsp + config.endingSeconds;
                    _ended = true;
                    break;
                }
                // 曲の構成(イントロ・周回ごとの変化)に合わせて層を切り替える
                if (_songMode && stepInBar == 0)
                {
                    long bar = _step / SongPlan.StepsPerBar;
                    SetLayerMask(SongForm.LayerMaskForBar(bar, _form, SongForm.SectionBars(_plan)));
                }

                // 小節の頭で次の plan に切り替え
                if (stepInBar == 0 && _pendingPlan != null)
                {
                    _plan = _pendingPlan;
                    _pendingPlan = null;
                    ApplyDelay(_plan);
                }

                // 層の増減は拍(または指定単位)の頭で
                int entered = 0;
                if (_step % quant == 0)
                {
                    for (int i = 0; i < _layerGains.Length; i++)
                    {
                        if (_layerGains[i] <= 0f && _layerTargets[i] > 0f) entered |= 1 << i;
                        _layerGains[i] = _layerTargets[i];
                    }
                }

                double samplesPerStep = _plan.StepSeconds * sr;
                _arranger.ScheduleStep(_plan, _step, _layerGains, _nextStepDsp * sr, samplesPerStep, (float)sr, _sink, entered);

                _nextStepDsp += _plan.StepSeconds;
                _step++;
            }
        }
    }
}
