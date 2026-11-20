using System.Collections.Generic;

namespace EmotionComposer.Music.Synth
{
    /// <summary>音色番号。InstrumentBank の並び順と一致させる。</summary>
    public enum InstrumentId
    {
        Piano = 0,
        Pad = 1,
        Bass = 2,
        Pluck = 3,
        Kick = 4,
        Snare = 5,
        HiHat = 6,
        Lead = 7,
        Bell = 8,
        Strings = 9,
        Crash = 10,
    }

    /// <summary>初期音色。アセット作成時に一度だけ使い、その後はInspectorで調整する。</summary>
    public static class DefaultInstruments
    {
        public static List<InstrumentPatch> Create()
        {
            var list = new List<InstrumentPatch>
            {
                // ピアノ風:三角波+1オクターブ上のサイン、減衰する
                new InstrumentPatch
                {
                    name = "Piano", wave1 = Waveform.Triangle, wave2 = Waveform.Sine, wave2Mix = 0.3f, wave2Octave = 1, wave2DetuneCents = 0f,
                    envelope = new Adsr(0.004f, 0.9f, 0.15f, 0.4f), gain = 0.35f,
                    cutoffHz = 2200f, cutoffEnvHz = 3000f, cutoffEnvDecay = 0.25f, keyTracking = 0.4f, delaySend = 0.15f,
                },
                // パッド:少しずらしたノコギリ波2つ、ゆっくり立ち上がる
                new InstrumentPatch
                {
                    name = "Pad", wave1 = Waveform.Saw, wave2 = Waveform.Saw, wave2Mix = 0.5f, wave2DetuneCents = 9f,
                    envelope = new Adsr(0.7f, 1.0f, 0.8f, 1.4f), gain = 0.16f,
                    cutoffHz = 1100f, keyTracking = 0.2f, vibratoCents = 3f, vibratoHz = 0.4f, delaySend = 0.3f,
                },
                // ベース:ノコギリ波+1オクターブ下のサイン
                new InstrumentPatch
                {
                    name = "Bass", wave1 = Waveform.Saw, wave2 = Waveform.Sine, wave2Mix = 0.55f, wave2Octave = -1, wave2DetuneCents = 0f,
                    envelope = new Adsr(0.004f, 0.25f, 0.6f, 0.12f), gain = 0.42f,
                    cutoffHz = 420f, cutoffEnvHz = 900f, cutoffEnvDecay = 0.12f, keyTracking = 0.2f,
                },
                // プラック:はじくような短い音
                new InstrumentPatch
                {
                    name = "Pluck", wave1 = Waveform.Saw, wave2 = Waveform.Square, wave2Mix = 0.3f, wave2DetuneCents = 5f,
                    envelope = new Adsr(0.002f, 0.35f, 0f, 0.2f), gain = 0.2f,
                    cutoffHz = 1300f, cutoffEnvHz = 3500f, cutoffEnvDecay = 0.12f, keyTracking = 0.3f, pan = 0.25f, delaySend = 0.35f,
                },
                // キック:サイン波の音程を急降下させる
                new InstrumentPatch
                {
                    name = "Kick", wave1 = Waveform.Sine, wave2 = Waveform.Sine, wave2Mix = 0f,
                    envelope = new Adsr(0.001f, 0.38f, 0f, 0.1f), gain = 0.95f, oneShot = true,
                    cutoffHz = 2500f, keyTracking = 0f, pitchDropSemitones = 26f, pitchDropTime = 0.03f,
                },
                // スネア:三角波+ノイズ
                new InstrumentPatch
                {
                    name = "Snare", wave1 = Waveform.Triangle, wave2 = Waveform.Sine, wave2Mix = 0f, noiseMix = 0.75f,
                    envelope = new Adsr(0.001f, 0.2f, 0f, 0.1f), gain = 0.42f, oneShot = true,
                    cutoffHz = 7000f, keyTracking = 0f, highpassHz = 160f, pitchDropSemitones = 10f, pitchDropTime = 0.02f, delaySend = 0.08f,
                },
                // ハイハット:高い音だけ残したノイズ
                new InstrumentPatch
                {
                    name = "HiHat", wave1 = Waveform.Noise, wave2 = Waveform.Noise, wave2Mix = 0f,
                    envelope = new Adsr(0.001f, 0.06f, 0f, 0.03f), gain = 0.22f, oneShot = true,
                    cutoffHz = 14000f, keyTracking = 0f, highpassHz = 7000f, pan = -0.2f,
                },
                // リード:メロディ用。軽いビブラート
                new InstrumentPatch
                {
                    name = "Lead", wave1 = Waveform.Square, wave2 = Waveform.Saw, wave2Mix = 0.3f, wave2DetuneCents = 4f,
                    envelope = new Adsr(0.02f, 0.3f, 0.6f, 0.25f), gain = 0.16f,
                    cutoffHz = 2400f, keyTracking = 0.3f, vibratoCents = 12f, vibratoHz = 5f, delaySend = 0.35f,
                },
                // ベル:サイン波+約3倍の倍音
                new InstrumentPatch
                {
                    name = "Bell", wave1 = Waveform.Sine, wave2 = Waveform.Sine, wave2Mix = 0.35f, wave2Octave = 1, wave2DetuneCents = 702f,
                    envelope = new Adsr(0.002f, 1.4f, 0f, 1.0f), gain = 0.2f,
                    cutoffHz = 6000f, keyTracking = 0.2f, pan = 0.3f, delaySend = 0.4f,
                },
                // ストリングス:高音パッド用
                new InstrumentPatch
                {
                    name = "Strings", wave1 = Waveform.Saw, wave2 = Waveform.Saw, wave2Mix = 0.5f, wave2DetuneCents = 12f,
                    envelope = new Adsr(0.45f, 0.6f, 0.85f, 1.0f), gain = 0.1f,
                    cutoffHz = 2200f, keyTracking = 0.2f, vibratoCents = 8f, vibratoHz = 5.5f, pan = -0.3f, delaySend = 0.25f,
                },
                // クラッシュ:長く響くノイズ
                new InstrumentPatch
                {
                    name = "Crash", wave1 = Waveform.Noise, wave2 = Waveform.Noise, wave2Mix = 0f,
                    envelope = new Adsr(0.001f, 1.4f, 0f, 0.5f), gain = 0.15f, oneShot = true,
                    cutoffHz = 11000f, keyTracking = 0f, highpassHz = 4000f, pan = 0.15f,
                },
            };
            return list;
        }
    }
}
