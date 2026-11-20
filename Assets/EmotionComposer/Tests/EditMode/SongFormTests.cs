using System;
using EmotionComposer.Music;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    /// <summary>曲の構成(イントロ・周回ごとの変化・ループの長さ)のテスト</summary>
    public class SongFormTests
    {
        private static int Bit(MusicLayer l) => 1 << (int)l;

        [Test]
        public void イントロは指定した数の楽器だけ()
        {
            var form = new SongFormSettings { introBars = 4, introLayers = 3 };
            for (int bar = 0; bar < 4; bar++) Assert.AreEqual(0b111, SongForm.LayerMaskForBar(bar, form, 4));
            Assert.AreEqual(SongForm.AllLayers, SongForm.LayerMaskForBar(4, form, 4), "イントロの後は全部");
        }

        [Test]
        public void 周回ごとに楽器の組み合わせが変わりくり返す()
        {
            var form = new SongFormSettings { introBars = 0, variation = true };
            int s0 = SongForm.LayerMaskForBar(0, form, 4);
            int s1 = SongForm.LayerMaskForBar(4, form, 4);
            int s2 = SongForm.LayerMaskForBar(8, form, 4);
            Assert.AreEqual(SongForm.AllLayers, s0);
            Assert.AreEqual(0, s1 & Bit(MusicLayer.Melody), "2周目はメロディを休む");
            Assert.AreEqual(0, s2 & Bit(MusicLayer.Drums), "3周目はドラムを抜く");
            Assert.AreEqual(s0, SongForm.LayerMaskForBar(16, form, 4), "4周でひと回りしてくり返す");
        }

        [Test]
        public void 変化を切ると本編はずっと全部()
        {
            var form = new SongFormSettings { introBars = 0, variation = false };
            for (int bar = 0; bar < 32; bar++) Assert.AreEqual(SongForm.AllLayers, SongForm.LayerMaskForBar(bar, form, 4));
        }

        [Test]
        public void つなぎ目なくループする長さはすべての素材の公倍数()
        {
            var plan = DemoSong.Create(); // 進行4小節・リズム1小節
            Assert.AreEqual(16, SongForm.SeamlessLoopBars(plan, new SongFormSettings { variation = true }));
            Assert.AreEqual(4, SongForm.SeamlessLoopBars(plan, new SongFormSettings { variation = false }));
            plan.melodyBars = 3;
            Assert.AreEqual(12, SongForm.SeamlessLoopBars(plan, new SongFormSettings { variation = false }));
            Assert.AreEqual(48, SongForm.SeamlessLoopBars(plan, new SongFormSettings { variation = true }));
        }
    }

    /// <summary>WAV書き出し(オフライン描画)のテスト</summary>
    public class OfflineRendererTests
    {
        private const int Sr = 22050;

        private static RenderSettings Settings() => new RenderSettings { sampleRate = Sr, voiceCount = 48, endingTailSeconds = 1.5f };

        private static SongPlan FastPlan()
        {
            var p = DemoSong.Create();
            p.bpm = 160;
            p.progression = new[] { 0, 3 };
            p.flavors = new[] { ChordFlavor.Triad, ChordFlavor.Triad };
            p.melody = Array.Empty<MotifNote>();
            return p;
        }

        private static float Peak(float[] d, int from, int to)
        {
            float m = 0f;
            for (int i = Math.Max(0, from); i < Math.Min(d.Length, to); i++) m = Math.Max(m, Math.Abs(d[i]));
            return m;
        }

        [Test]
        public void エンディング付きは指定の小節数と余白の長さで最後は静かになる()
        {
            var plan = FastPlan();
            var form = new SongFormSettings { introBars = 1, introLayers = 2 };
            var data = OfflineRenderer.RenderWithEnding(plan, DefaultInstruments.Create(), form, 4, Settings());
            double expectSamples = 4 * 16 * plan.StepSeconds * Sr + 1.5 * Sr;
            Assert.AreEqual(expectSamples, data.Length / 2.0, 2.0);
            Assert.Greater(Peak(data, 0, data.Length), 0.05f, "音が入っている");
            foreach (var v in data) Assert.IsFalse(float.IsNaN(v));
        }

        [Test]
        public void ループはちょうど本編の小節数ぶんの長さ()
        {
            var plan = FastPlan();
            var form = new SongFormSettings { introBars = 1, variation = false };
            var data = OfflineRenderer.RenderSeamlessLoop(plan, DefaultInstruments.Create(), form, Settings(), out int bars);
            Assert.AreEqual(2, bars, "進行2小節・リズム1小節 → 2小節");
            double expect = Math.Round(bars * 16 * plan.StepSeconds * Sr * 2) - Math.Round(bars * 16 * plan.StepSeconds * Sr);
            Assert.AreEqual(expect, data.Length / 2.0, 1.0);
        }

        [Test]
        public void ループの頭には前の周の残響が入っていて無音から始まらない()
        {
            var plan = FastPlan();
            var form = new SongFormSettings { introBars = 0, variation = false };
            var data = OfflineRenderer.RenderSeamlessLoop(plan, DefaultInstruments.Create(), form, Settings(), out _);
            // 頭の数ミリ秒にも音がある(前の周のパッドやディレイが鳴り続けている)
            Assert.Greater(Peak(data, 0, (int)(0.005 * Sr) * 2), 0.001f);
        }

        [Test]
        public void ループの終わりと頭がなめらかにつながる()
        {
            var plan = FastPlan();
            var form = new SongFormSettings { introBars = 0, variation = false };
            var d = OfflineRenderer.RenderSeamlessLoop(plan, DefaultInstruments.Create(), form, Settings(), out _);
            // ふだんの隣り合うサンプルの差の最大と比べて、終わり→頭の段差が大きくない
            float maxStep = 0f;
            for (int i = 2; i < d.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(d[i] - d[i - 2]));
            float jumpL = Math.Abs(d[0] - d[d.Length - 2]);
            float jumpR = Math.Abs(d[1] - d[d.Length - 1]);
            Assert.LessOrEqual(jumpL, maxStep * 1.05f + 1e-4f);
            Assert.LessOrEqual(jumpR, maxStep * 1.05f + 1e-4f);
        }

        [Test]
        public void WAVの形式が正しい()
        {
            var samples = new float[] { 0f, 0f, 0.5f, -0.5f, 1f, -1f };
            var wav = OfflineRenderer.ToWav(samples, 2, 44100, false);
            Assert.AreEqual(44 + samples.Length * 2, wav.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
            Assert.AreEqual(44100, BitConverter.ToInt32(wav, 24));
            Assert.AreEqual(2, BitConverter.ToInt16(wav, 22));
            Assert.AreEqual(16, BitConverter.ToInt16(wav, 34));
            Assert.AreEqual(32767, BitConverter.ToInt16(wav, 44 + 8));  // 1.0
            Assert.AreEqual(-32767, BitConverter.ToInt16(wav, 44 + 10)); // -1.0
        }
    }
}
