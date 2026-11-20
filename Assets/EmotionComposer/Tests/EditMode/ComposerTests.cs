using System.Collections.Generic;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    /// <summary>感情→作曲(MusicComposer)のテスト</summary>
    public class ComposerTests
    {
        private static readonly ComposerSettings Cfg = new ComposerSettings();
        private static readonly MaterialSet Mat = DefaultMaterials.Create();

        private static EmotionState S(float v, float a, float d, float c = 0.6f) => new EmotionState(v, a, d, c, 9, 3, 3, 3);

        private static SongPlan Compose(EmotionState s, ulong keySeed = 11, ulong seed = 22) =>
            new MusicComposer().Compose(s, keySeed, seed, Cfg, Mat);

        [Test]
        public void 明るい回答と暗い回答ではっきり違う曲になる()
        {
            var bright = Compose(S(0.8f, 0.6f, 0.5f, 0.8f));
            var dark = Compose(S(-0.8f, -0.6f, -0.5f, 0.3f));

            Assert.AreEqual(ScaleMode.Lydian, bright.mode);
            Assert.AreEqual(ScaleMode.Phrygian, dark.mode);
            Assert.Greater(bright.bpm, dark.bpm + 40, "テンポが大きく違う");
            Assert.Greater(bright.velocityScale, dark.velocityScale);
            Assert.AreNotEqual(bright.kick, dark.kick, "リズムが違う");
            Assert.AreNotEqual(bright.melodyPatch, dark.melodyPatch, "メロディの音色が違う");
        }

        [TestCase(0.8f, ScaleMode.Lydian)]
        [TestCase(0.3f, ScaleMode.Ionian)]
        [TestCase(0f, ScaleMode.Dorian)]
        [TestCase(-0.3f, ScaleMode.Aeolian)]
        [TestCase(-0.8f, ScaleMode.Phrygian)]
        public void Valenceでスケールが決まる(float v, ScaleMode expected)
        {
            Assert.AreEqual(expected, Compose(S(v, 0f, 0f)).mode);
        }

        [Test]
        public void Arousalが高いほどテンポが速い()
        {
            double prev = 0;
            for (float a = -1f; a <= 1.001f; a += 0.25f)
            {
                double bpm = Compose(S(0f, a, 0f)).bpm;
                Assert.GreaterOrEqual(bpm, prev);
                prev = bpm;
            }
            Assert.AreEqual(Cfg.minBpm, Compose(S(0f, -1f, 0f)).bpm, 1.0);
            Assert.AreEqual(Cfg.maxBpm, Compose(S(0f, 1f, 0f)).bpm, 1.0);
        }

        [Test]
        public void Dominanceで低音の厚みと音色が変わる()
        {
            var strong = Compose(S(0.3f, 0.3f, 0.8f));
            var weak = Compose(S(0.3f, 0.3f, -0.8f));
            Assert.Less(strong.bassOctave, weak.bassOctave, "強いと低音がより低い");
            Assert.Greater(strong.bassVelocity, weak.bassVelocity);
            Assert.AreEqual(InstrumentId.Lead, strong.melodyPatch);
            Assert.AreEqual(InstrumentId.Bell, weak.melodyPatch);
        }

        [Test]
        public void 同じ入力なら同じ曲になる()
        {
            var a = Compose(S(0.2f, -0.4f, 0.1f, 0.35f), 5, 777);
            var b = Compose(S(0.2f, -0.4f, 0.1f, 0.35f), 5, 777);
            Assert.AreEqual(a.description, b.description);
            Assert.AreEqual(a.rootMidi, b.rootMidi);
            CollectionAssert.AreEqual(a.progression, b.progression);
            CollectionAssert.AreEqual(a.flavors, b.flavors);
            Assert.AreEqual(a.melody.Length, b.melody.Length);
        }

        [Test]
        public void キーはキー用シードだけで決まる()
        {
            int root = Compose(S(0.5f, 0f, 0f), 99, 1).rootMidi;
            for (ulong seed = 2; seed < 20; seed++)
                Assert.AreEqual(root, Compose(S(-0.5f, 0.5f, 0f), 99, seed).rootMidi);
        }

        [Test]
        public void 感情が同じなら回答ごとに素材が入れ替わらない()
        {
            var first = Compose(S(0.8f, 0.6f, 0.5f), 42, 1);
            for (ulong seed = 2; seed < 30; seed++)
            {
                var p = Compose(S(0.8f, 0.6f, 0.5f), 42, seed);
                Assert.AreEqual(first.kick, p.kick, "リズムが同じ");
                CollectionAssert.AreEqual(first.progression, p.progression, "進行が同じ");
                Assert.AreEqual(first.melody.Length, p.melody.Length, "モチーフが同じ");
            }
        }

        [Test]
        public void 確信度が低いと不安定な響きとゆらぎが増える()
        {
            int unstableLow = 0, unstableHigh = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                unstableLow += CountUnstable(Compose(S(0.3f, 0f, 0f, 0.1f), 1, seed));
                unstableHigh += CountUnstable(Compose(S(0.3f, 0f, 0f, 0.95f), 1, seed));
            }
            Assert.Greater(unstableLow, unstableHigh);
            Assert.Greater(Compose(S(0f, 0f, 0f, 0.1f)).humanizeMs, Compose(S(0f, 0f, 0f, 0.9f)).humanizeMs);
            Assert.AreEqual(0f, Compose(S(0f, 0f, 0f, 1f)).humanizeMs, 1e-4f);
        }

        [Test]
        public void 確信度が高い長調は最後にV7で解決に向かう()
        {
            var plan = Compose(S(0.3f, 0f, 0f, 0.9f));
            Assert.AreEqual(ScaleMode.Ionian, plan.mode);
            if (plan.progression[0] == 0)
            {
                Assert.AreEqual(4, plan.progression[plan.progression.Length - 1]);
                Assert.AreEqual(ChordFlavor.Seventh, plan.flavors[plan.flavors.Length - 1]);
            }
        }

        [Test]
        public void 素材が空でも曲は作れる()
        {
            var plan = new MusicComposer().Compose(S(0f, 0f, 0f), 1, 1, null, new MaterialSet());
            Assert.IsNotNull(plan);
            Assert.Greater(plan.progression.Length, 0);
        }

        [Test]
        public void あらゆる感情で作った曲が問題なく鳴らせる()
        {
            var arr = new Arranger();
            var sink = new CountSink();
            var gains = new float[SongPlan.LayerCount];
            for (int i = 0; i < gains.Length; i++) gains[i] = 1f;
            float[] vals = { -1f, -0.5f, 0f, 0.5f, 1f };
            foreach (var v in vals)
            foreach (var a in vals)
            foreach (var d in vals)
            {
                var plan = Compose(S(v, a, d, 0.5f));
                double sps = plan.StepSeconds * 48000.0;
                for (long s = 0; s < 4 * SongPlan.StepsPerBar; s++)
                    arr.ScheduleStep(plan, s, gains, s * sps, sps, 48000f, sink);
            }
            Assert.Greater(sink.count, 0);
            Assert.AreEqual(0, sink.bad, "MIDI番号が可聴域外の音がある");
        }

        private static int CountUnstable(SongPlan p)
        {
            int n = 0;
            foreach (var f in p.flavors)
                if ((f & (ChordFlavor.Sus2 | ChordFlavor.Sus4 | ChordFlavor.Ninth)) != 0) n++;
            return n;
        }

        private sealed class CountSink : INoteSink
        {
            public int count, bad;
            public void Schedule(in NoteEvent e)
            {
                count++;
                if (e.midi < 12 || e.midi > 120 || e.durationSamples <= 0) bad++;
            }
        }
    
        [Test]
        public void LoudnessCompensationByArousal()
        {
            // 激しい曲は少し下げ、穏やかな曲は少し上げる。覚醒度 0 では補正なし
            Assert.AreEqual(1f, Compose(S(0f, 0f, 0f)).outputGain, 1e-4f);
            float calm = Compose(S(0f, -0.8f, 0f)).outputGain;
            float intense = Compose(S(0f, 0.8f, 0f)).outputGain;
            Assert.Greater(calm, 1f);
            Assert.Less(intense, 1f);
            Assert.AreEqual(1f, calm * intense, 1e-3f); // 対称
        }
    }
}
