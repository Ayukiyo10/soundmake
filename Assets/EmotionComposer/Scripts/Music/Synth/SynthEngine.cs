using System;
using System.Collections.Generic;
using System.Threading;

namespace EmotionComposer.Music.Synth
{
    /// <summary>
    /// コードで音を合成するエンジン(UnityEngine非依存)。
    /// ・メインスレッド:Schedule() で発音を予約、SetPatches() で音色を差し替え
    /// ・オーディオスレッド:Render() で波形を書き出す
    /// Render 内では new・ログ出力・LINQ を使わない(GCアロケーション対策)。
    /// 同じクラスをオフライン(WAV書き出し)でも使う。
    /// </summary>
    public sealed class SynthEngine
    {
        public const int MaxBlockFrames = 4096;

        private readonly float _sampleRate;
        private readonly SynthVoice[] _voices;
        private readonly NoteEventQueue _queue;
        private readonly NoteEvent[] _pending = new NoteEvent[1024];
        private int _pendingCount;

        private readonly float[] _mixL = new float[MaxBlockFrames];
        private readonly float[] _mixR = new float[MaxBlockFrames];
        private readonly float[] _sendL = new float[MaxBlockFrames];
        private readonly float[] _sendR = new float[MaxBlockFrames];

        // ディレイ(ピンポン)
        private readonly float[] _delayL;
        private readonly float[] _delayR;
        private int _delayWrite;
        private float _delayDampL, _delayDampR;

        private PatchParams[] _patches = new PatchParams[0]; // 配列ごと差し替える
        private uint _noiseSeed = 0x9E3779B9u;

        // メインスレッドから書き込む値(float/int の書き込みは原子的)
        private float _targetGain = 0.8f;
        private float _currentGain;
        private int _delaySamples;
        private float _delayFeedback = 0.35f;
        private float _delayWet = 0.3f;
        private int _stopRequested;

        public float SampleRate => _sampleRate;
        /// <summary>直前のブロックの最大音量(開発用のメーター)</summary>
        public float LastPeak => Volatile.Read(ref _lastPeak);
        private float _lastPeak;
        public int PatchCount => _patches.Length;
        /// <summary>最後に処理したブロックの終わり(絶対サンプル)</summary>
        public long RenderedSample => Interlocked.Read(ref _renderedSample);
        private long _renderedSample;

        // ---- 処理の重さの計測(開発用。オーディオスレッドで書き、メインスレッドで読む) ----
        private long _profRenderTicks;
        private long _profRenderFrames;
        private int _profMaxLoadPermille;

        /// <summary>
        /// 前回呼んでからの音声処理の重さを返してリセットする。
        /// avgLoad = 計算時間 / 音の長さ(1.0 で間に合わない限界)、maxLoad = 1回の呼び出しで最も重かったときの値
        /// </summary>
        public void TakeProfile(out double avgLoad, out double maxLoad)
        {
            long ticks = Interlocked.Exchange(ref _profRenderTicks, 0);
            long frames = Interlocked.Exchange(ref _profRenderFrames, 0);
            int maxPermille = Interlocked.Exchange(ref _profMaxLoadPermille, 0);
            double seconds = ticks / (double)System.Diagnostics.Stopwatch.Frequency;
            avgLoad = frames > 0 ? seconds / (frames / (double)_sampleRate) : 0;
            maxLoad = maxPermille / 1000.0;
        }

        public SynthEngine(float sampleRate, int voiceCount = 64, int queueCapacity = 4096)
        {
            _sampleRate = sampleRate;
            _voices = new SynthVoice[voiceCount];
            for (int i = 0; i < voiceCount; i++) _voices[i] = new SynthVoice();
            _queue = new NoteEventQueue(queueCapacity);
            int maxDelay = (int)(sampleRate * 2f);
            _delayL = new float[maxDelay];
            _delayR = new float[maxDelay];
            _delaySamples = (int)(sampleRate * 0.375f);
        }

        // ------------------------------------------------------------------
        // メインスレッド用
        // ------------------------------------------------------------------

        /// <summary>音色一覧を設定する(メインスレッド)。</summary>
        public void SetPatches(IReadOnlyList<InstrumentPatch> patches)
        {
            var arr = new PatchParams[patches.Count];
            for (int i = 0; i < arr.Length; i++) arr[i] = PatchParams.From(patches[i], _sampleRate);
            Volatile.Write(ref _patches, arr);
        }

        /// <summary>発音を予約する(メインスレッド)。キューがいっぱいなら false。</summary>
        public bool Schedule(in NoteEvent e) => _queue.TryEnqueue(e);

        /// <summary>全体の音量(0〜1)。ブロックごとになめらかに追従する。</summary>
        public float MasterGain
        {
            get => Volatile.Read(ref _targetGain);
            set => Volatile.Write(ref _targetGain, value < 0f ? 0f : value);
        }

        /// <summary>ディレイの設定(秒・フィードバック・ウェット)</summary>
        public void SetDelay(float seconds, float feedback, float wet)
        {
            int s = (int)(seconds * _sampleRate);
            if (s < 1) s = 1;
            if (s >= _delayL.Length) s = _delayL.Length - 1;
            Volatile.Write(ref _delaySamples, s);
            Volatile.Write(ref _delayFeedback, feedback < 0f ? 0f : (feedback > 0.95f ? 0.95f : feedback));
            Volatile.Write(ref _delayWet, wet < 0f ? 0f : wet);
        }

        /// <summary>鳴っている音と予約をすべて止める(メインスレッド)。</summary>
        public void StopAll() => Volatile.Write(ref _stopRequested, 1);

        // ------------------------------------------------------------------
        // オーディオスレッド用
        // ------------------------------------------------------------------

        /// <summary>
        /// インターリーブされた data に書き出す(上書き)。blockStartSample はこのバッファ先頭の絶対サンプル位置。
        /// </summary>
        public void Render(float[] data, int channels, long blockStartSample)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            int totalFrames = data.Length / channels;
            int done = 0;
            while (done < totalFrames)
            {
                int frames = Math.Min(MaxBlockFrames, totalFrames - done);
                RenderBlock(blockStartSample + done, frames);
                WriteOut(data, channels, done, frames);
                done += frames;
            }
            Interlocked.Exchange(ref _renderedSample, blockStartSample + totalFrames);

            long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            Interlocked.Add(ref _profRenderTicks, dt);
            Interlocked.Add(ref _profRenderFrames, totalFrames);
            if (totalFrames > 0)
            {
                int permille = (int)(dt / (double)System.Diagnostics.Stopwatch.Frequency / (totalFrames / (double)_sampleRate) * 1000.0);
                if (permille > Volatile.Read(ref _profMaxLoadPermille)) Volatile.Write(ref _profMaxLoadPermille, permille);
            }
        }

        private void RenderBlock(long blockStart, int frames)
        {
            Array.Clear(_mixL, 0, frames);
            Array.Clear(_mixR, 0, frames);
            Array.Clear(_sendL, 0, frames);
            Array.Clear(_sendR, 0, frames);

            var patches = Volatile.Read(ref _patches);

            if (Interlocked.Exchange(ref _stopRequested, 0) == 1)
            {
                while (_queue.TryDequeue(out _)) { }
                _pendingCount = 0;
                for (int v = 0; v < _voices.Length; v++) _voices[v].ForceRelease();
            }

            // キューから保留リストへ
            while (_pendingCount < _pending.Length && _queue.TryDequeue(out var e))
            {
                _pending[_pendingCount++] = e;
            }

            // このブロック内に始まる音を発音させる(サンプル単位で正確な位置から)
            long blockEnd = blockStart + frames;
            for (int i = 0; i < _pendingCount;)
            {
                var e = _pending[i];
                if (e.startSample < blockEnd)
                {
                    if (e.patch >= 0 && e.patch < patches.Length)
                    {
                        int offset = (int)Math.Max(0, e.startSample - blockStart);
                        var voice = FindVoice();
                        _noiseSeed = _noiseSeed * 1664525u + 1013904223u;
                        voice.Start(e, patches[e.patch], _sampleRate, offset, _noiseSeed);
                    }
                    _pending[i] = _pending[--_pendingCount]; // 入れ替えて削除
                }
                else
                {
                    i++;
                }
            }

            for (int v = 0; v < _voices.Length; v++)
            {
                if (_voices[v].IsActive) _voices[v].Render(_mixL, _mixR, _sendL, _sendR, frames, blockStart);
            }

            ProcessDelay(frames);
        }

        private SynthVoice FindVoice()
        {
            SynthVoice quietest = _voices[0];
            for (int i = 0; i < _voices.Length; i++)
            {
                var v = _voices[i];
                if (!v.IsActive) return v;
                // 空きがなければ、一番小さい音(同じなら古い音)を奪う
                if (v.Level < quietest.Level || (v.Level == quietest.Level && v.StartSample < quietest.StartSample)) quietest = v;
            }
            quietest.Kill();
            return quietest;
        }

        private void ProcessDelay(int frames)
        {
            int len = _delayL.Length;
            int delay = Volatile.Read(ref _delaySamples);
            float fb = Volatile.Read(ref _delayFeedback);
            float wet = Volatile.Read(ref _delayWet);
            for (int i = 0; i < frames; i++)
            {
                int read = _delayWrite - delay;
                if (read < 0) read += len;
                float outL = _delayL[read];
                float outR = _delayR[read];
                // 繰り返すたびに少しこもらせる
                _delayDampL += 0.35f * (outL - _delayDampL);
                _delayDampR += 0.35f * (outR - _delayDampR);
                // 左右を入れ替えて返す(ピンポン)
                _delayL[_delayWrite] = _sendL[i] + _delayDampR * fb;
                _delayR[_delayWrite] = _sendR[i] + _delayDampL * fb;
                _delayWrite++;
                if (_delayWrite >= len) _delayWrite = 0;
                _mixL[i] += outL * wet;
                _mixR[i] += outR * wet;
            }
        }

        private void WriteOut(float[] data, int channels, int frameOffset, int frames)
        {
            float target = Volatile.Read(ref _targetGain);
            // 1ブロックで約5msかけて目標音量に近づける(プチノイズ防止)
            float step = (target - _currentGain) / Math.Max(1, frames);
            float peak = 0f;
            for (int i = 0; i < frames; i++)
            {
                _currentGain += step;
                float l = SoftClip(_mixL[i] * _currentGain);
                float r = SoftClip(_mixR[i] * _currentGain);
                float al = l < 0f ? -l : l, ar = r < 0f ? -r : r;
                if (al > peak) peak = al;
                if (ar > peak) peak = ar;
                int idx = (frameOffset + i) * channels;
                if (channels == 1)
                {
                    data[idx] = (l + r) * 0.5f;
                }
                else
                {
                    data[idx] = l;
                    data[idx + 1] = r;
                    for (int c = 2; c < channels; c++) data[idx + c] = 0f;
                }
            }
            _currentGain = target;
            Volatile.Write(ref _lastPeak, peak);
        }

        /// <summary>なめらかな飽和(tanh の近似)。音割れを防ぐ</summary>
        private static float SoftClip(float x)
        {
            if (x > 3f) return 1f;
            if (x < -3f) return -1f;
            float x2 = x * x;
            return x * (27f + x2) / (27f + 9f * x2);
        }
    }
}
