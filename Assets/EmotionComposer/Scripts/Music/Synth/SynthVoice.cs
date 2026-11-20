using System;

namespace EmotionComposer.Music.Synth
{
    /// <summary>
    /// オーディオスレッドで使う、音色を前計算した値。
    /// InstrumentPatch(編集用)から作り、配列ごと差し替える。
    /// </summary>
    internal struct PatchParams
    {
        public Waveform wave1, wave2;
        public float wave2Mix, wave2Ratio, noiseMix, osc1Mix;
        public float attackSamples, decayCoef, sustain, releaseCoef;
        public float gain;
        public float cutoffHz, cutoffEnvHz, cutoffEnvDecaySamples, highpassHz, keyTracking;
        public float pitchDrop, pitchDropSamples;
        public float vibratoCents, vibratoHz;
        public float panL, panR, delaySend;
        public bool oneShot;

        public static PatchParams From(InstrumentPatch p, float sampleRate)
        {
            var r = new PatchParams
            {
                wave1 = p.wave1,
                wave2 = p.wave2,
                wave2Mix = Clamp01(p.wave2Mix),
                wave2Ratio = (float)(Math.Pow(2.0, p.wave2DetuneCents / 1200.0) * Math.Pow(2.0, p.wave2Octave)),
                noiseMix = Clamp01(p.noiseMix),
                attackSamples = Math.Max(1f, p.envelope.attack * sampleRate),
                // 指数カーブ:時定数を指定時間の1/5にして、指定時間でほぼ収束させる
                decayCoef = ExpCoef(p.envelope.decay, sampleRate),
                sustain = p.oneShot ? 0f : Clamp01(p.envelope.sustain),
                releaseCoef = ExpCoef(p.envelope.release, sampleRate),
                gain = p.gain,
                cutoffHz = Math.Max(20f, p.cutoffHz),
                cutoffEnvHz = Math.Max(0f, p.cutoffEnvHz),
                cutoffEnvDecaySamples = Math.Max(1f, p.cutoffEnvDecay * sampleRate),
                highpassHz = Math.Max(0f, p.highpassHz),
                keyTracking = Clamp01(p.keyTracking),
                pitchDrop = p.pitchDropSemitones,
                pitchDropSamples = Math.Max(1f, p.pitchDropTime * sampleRate),
                vibratoCents = p.vibratoCents,
                vibratoHz = p.vibratoHz,
                delaySend = Clamp01(p.delaySend),
                oneShot = p.oneShot,
            };
            r.osc1Mix = 1f - r.wave2Mix;
            // 等パワーのパン
            double angle = (Clamp(p.pan, -1f, 1f) + 1.0) * Math.PI * 0.25;
            r.panL = (float)Math.Cos(angle);
            r.panR = (float)Math.Sin(angle);
            return r;
        }

        private static float ExpCoef(float seconds, float sampleRate)
        {
            double tau = Math.Max(1e-4, seconds * 0.2) * sampleRate;
            return (float)Math.Exp(-1.0 / tau);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp(float v, float a, float b) => v < a ? a : (v > b ? b : v);
    }

    /// <summary>
    /// 1音ぶんの発音体。エンジンが事前に必要数だけ作って使い回す(GCなし)。
    /// </summary>
    internal sealed class SynthVoice
    {
        private enum Stage { Off, Attack, Decay, Sustain, Release }

        private const int ControlInterval = 32; // 音程やフィルタはこの間隔で更新(軽量化)
        private const float SilenceLevel = 0.0001f;
        private const double TwoPi = Math.PI * 2.0;

        private Stage _stage = Stage.Off;
        private PatchParams _p;
        private long _releaseSample;
        private int _startOffset;
        private long _age;
        private float _level;
        private float _velocity;
        private double _phase1, _phase2;
        private double _baseInc; // 1サンプルあたりの位相の進み(周波数/サンプルレート)
        private double _inc1, _inc2;
        private float _lpA, _hpA;
        private float _lp1, _lp2, _hp;
        private uint _noise = 2463534242u;
        private float _sampleRate;
        private float _freq;

        public bool IsActive => _stage != Stage.Off;
        public long StartSample { get; private set; }
        public float Level => _level;

        public void Start(in NoteEvent e, in PatchParams p, float sampleRate, int startOffset, uint noiseSeed)
        {
            _p = p;
            _sampleRate = sampleRate;
            StartSample = e.startSample;
            _releaseSample = e.startSample + Math.Max(1, e.durationSamples);
            _startOffset = startOffset;
            _age = 0;
            _level = 0f;
            // 曲の音は 1 まで。効果音は音楽に埋もれないよう 1 を超えて渡すことがある
            _velocity = e.velocity < 0f ? 0f : (e.velocity > 4f ? 4f : e.velocity);
            _phase1 = 0.0;
            _phase2 = 0.25; // 2つの波形の位相を少しずらして打ち消し合いを防ぐ
            _freq = (float)MusicMath.MidiToFrequency(e.midi);
            _baseInc = _freq / sampleRate;
            _lp1 = _lp2 = _hp = 0f;
            _noise = noiseSeed == 0 ? 1u : noiseSeed;
            _stage = Stage.Attack;
            UpdateControl();
        }

        /// <summary>すぐにリリースへ移る(全停止用)</summary>
        public void ForceRelease()
        {
            if (_stage != Stage.Off) _stage = Stage.Release;
        }

        public void Kill() => _stage = Stage.Off;

        private void UpdateControl()
        {
            // 音程:ピッチの急降下+ビブラート
            double semis = 0.0;
            if (_p.pitchDrop != 0f) semis += _p.pitchDrop * Math.Exp(-_age / (double)_p.pitchDropSamples);
            if (_p.vibratoCents != 0f) semis += _p.vibratoCents * 0.01 * Math.Sin(TwoPi * _p.vibratoHz * _age / _sampleRate);
            double mul = semis == 0.0 ? 1.0 : Math.Pow(2.0, semis / 12.0);
            _inc1 = _baseInc * mul;
            _inc2 = _inc1 * _p.wave2Ratio;

            // ローパス:基本値 × 音程追従 + エンベロープ
            double cutoff = _p.cutoffHz * Math.Pow(Math.Max(0.1, _freq / 261.63), _p.keyTracking);
            if (_p.cutoffEnvHz > 0f) cutoff += _p.cutoffEnvHz * Math.Exp(-_age / (double)_p.cutoffEnvDecaySamples);
            cutoff = Math.Min(cutoff, _sampleRate * 0.45);
            _lpA = (float)(1.0 - Math.Exp(-TwoPi * cutoff / _sampleRate));
            _hpA = _p.highpassHz > 0f ? (float)(1.0 - Math.Exp(-TwoPi * _p.highpassHz / _sampleRate)) : 0f;
        }

        /// <summary>
        /// count サンプルぶんを mix に足し込む。blockStart はこのブロック先頭の絶対サンプル位置。
        /// </summary>
        public void Render(float[] mixL, float[] mixR, float[] sendL, float[] sendR, int count, long blockStart)
        {
            if (_stage == Stage.Off) return;
            int i = _startOffset;
            _startOffset = 0;
            float attackStep = 1f / _p.attackSamples;

            for (; i < count; i++)
            {
                if ((_age & (ControlInterval - 1)) == 0) UpdateControl();

                // ---- エンベロープ ----
                switch (_stage)
                {
                    case Stage.Attack:
                        _level += attackStep;
                        if (_level >= 1f) { _level = 1f; _stage = Stage.Decay; }
                        break;
                    case Stage.Decay:
                        _level = _p.sustain + (_level - _p.sustain) * _p.decayCoef;
                        if (_p.oneShot)
                        {
                            if (_level < SilenceLevel) { _stage = Stage.Off; return; }
                        }
                        else if (_level - _p.sustain < 0.001f) { _level = _p.sustain; _stage = Stage.Sustain; }
                        break;
                    case Stage.Sustain:
                        break;
                    case Stage.Release:
                        _level *= _p.releaseCoef;
                        if (_level < SilenceLevel) { _stage = Stage.Off; return; }
                        break;
                }
                if (!_p.oneShot && _stage != Stage.Release && blockStart + i >= _releaseSample) _stage = Stage.Release;

                // ---- オシレーター ----
                float s = _p.osc1Mix * Osc(_p.wave1, _phase1, _inc1);
                if (_p.wave2Mix > 0f) s += _p.wave2Mix * Osc(_p.wave2, _phase2, _inc2);
                if (_p.noiseMix > 0f) s += _p.noiseMix * NextNoise();
                _phase1 += _inc1; if (_phase1 >= 1.0) _phase1 -= 1.0;
                _phase2 += _inc2; if (_phase2 >= 1.0) _phase2 -= 1.0;

                // ---- フィルタ(1次ローパス×2 = 12dB/oct、必要ならハイパス) ----
                _lp1 += _lpA * (s - _lp1);
                _lp2 += _lpA * (_lp1 - _lp2);
                s = _lp2;
                if (_hpA > 0f)
                {
                    _hp += _hpA * (s - _hp);
                    s -= _hp;
                }

                s *= _level * _velocity * _p.gain;
                mixL[i] += s * _p.panL;
                mixR[i] += s * _p.panR;
                if (_p.delaySend > 0f)
                {
                    sendL[i] += s * _p.panL * _p.delaySend;
                    sendR[i] += s * _p.panR * _p.delaySend;
                }
                _age++;
            }
        }

        private float Osc(Waveform w, double t, double dt)
        {
            switch (w)
            {
                case Waveform.Sine:
                    return (float)Math.Sin(t * TwoPi);
                case Waveform.Triangle:
                    return (float)(1.0 - 4.0 * Math.Abs(t - 0.5));
                case Waveform.Square:
                {
                    double v = t < 0.5 ? 1.0 : -1.0;
                    v += PolyBlep(t, dt);
                    double t2 = t + 0.5; if (t2 >= 1.0) t2 -= 1.0;
                    v -= PolyBlep(t2, dt);
                    return (float)(v * 0.7); // 矩形は音が大きいので少し下げる
                }
                case Waveform.Saw:
                    return (float)(2.0 * t - 1.0 - PolyBlep(t, dt));
                default:
                    return NextNoise();
            }
        }

        /// <summary>折り返しノイズを減らす補正(PolyBLEP)</summary>
        private static double PolyBlep(double t, double dt)
        {
            if (dt <= 0.0) return 0.0;
            if (t < dt) { t /= dt; return t + t - t * t - 1.0; }
            if (t > 1.0 - dt) { t = (t - 1.0) / dt; return t * t + t + t + 1.0; }
            return 0.0;
        }

        private float NextNoise()
        {
            // xorshift32
            uint x = _noise;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            _noise = x;
            return (x / (float)uint.MaxValue) * 2f - 1f;
        }
    }
}
