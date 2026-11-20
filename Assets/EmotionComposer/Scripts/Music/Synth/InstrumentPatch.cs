using System;

namespace EmotionComposer.Music.Synth
{
    /// <summary>オシレーターの波形</summary>
    public enum Waveform
    {
        Sine = 0,
        Triangle = 1,
        Square = 2,
        Saw = 3,
        Noise = 4,
    }

    /// <summary>音量の時間変化(秒)</summary>
    [Serializable]
    public sealed class Adsr
    {
        public float attack = 0.01f;
        public float decay = 0.2f;
        /// <summary>0〜1</summary>
        public float sustain = 0.7f;
        public float release = 0.3f;

        public Adsr() { }

        public Adsr(float a, float d, float s, float r)
        {
            attack = a; decay = d; sustain = s; release = r;
        }
    }

    /// <summary>
    /// 音色の定義。2つのオシレーター+ノイズ → ローパス(+ハイパス) → ADSR → パン。
    /// ドラムはピッチの急降下(pitchDrop)と oneShot で作る。
    /// </summary>
    [Serializable]
    public sealed class InstrumentPatch
    {
        public string name = "Patch";

        public Waveform wave1 = Waveform.Saw;
        public Waveform wave2 = Waveform.Saw;
        /// <summary>オシレーター2の混ぜる量(0〜1)</summary>
        public float wave2Mix = 0.5f;
        /// <summary>オシレーター2のずらし(セント)。わずかにずらすと厚みが出る</summary>
        public float wave2DetuneCents = 7f;
        /// <summary>オシレーター2のオクターブ</summary>
        public int wave2Octave = 0;
        /// <summary>ノイズを混ぜる量(0〜1)</summary>
        public float noiseMix = 0f;

        public Adsr envelope = new Adsr();
        /// <summary>音量</summary>
        public float gain = 0.3f;

        /// <summary>ローパスの基本カットオフ(Hz)</summary>
        public float cutoffHz = 4000f;
        /// <summary>発音直後にカットオフへ足す量(Hz)。時間とともに減る</summary>
        public float cutoffEnvHz = 0f;
        /// <summary>カットオフの減衰時間(秒)</summary>
        public float cutoffEnvDecay = 0.2f;
        /// <summary>ハイパス(Hz)。0なら無効。ハイハットなどに使う</summary>
        public float highpassHz = 0f;
        /// <summary>音程に合わせてカットオフを上げる割合(0〜1)</summary>
        public float keyTracking = 0.3f;

        /// <summary>発音直後の音程の上げ幅(半音)。キックなどで急降下させる</summary>
        public float pitchDropSemitones = 0f;
        /// <summary>音程が戻るまでの時間(秒)</summary>
        public float pitchDropTime = 0.05f;

        /// <summary>ビブラートの深さ(セント)と速さ(Hz)</summary>
        public float vibratoCents = 0f;
        public float vibratoHz = 5f;

        /// <summary>左右(-1〜1)</summary>
        public float pan = 0f;
        /// <summary>ディレイ(残響)に送る量(0〜1)</summary>
        public float delaySend = 0f;

        /// <summary>true なら長さを無視して減衰だけで鳴らす(ドラム用)</summary>
        public bool oneShot = false;
    }
}
