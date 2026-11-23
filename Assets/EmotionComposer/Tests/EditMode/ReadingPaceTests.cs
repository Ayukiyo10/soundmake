using EmotionComposer.Music.Composition;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    public sealed class ReadingPaceTests
    {
        private static ComposerSettings Cfg() => new ComposerSettings(); // 目安 8文字/秒、0.5倍〜2倍

        [Test]
        public void FastReaderIsZeroAndSlowReaderIsOne()
        {
            // 40文字 → 目安5秒。1秒で進む=0.2倍(せっかち)、15秒かける=3倍(じっくり)
            Assert.AreEqual(0f, ReadingPace.Score(new[] { 1f, 1f, 1f }, new[] { 40, 40, 40 }, false, Cfg()), 1e-4);
            Assert.AreEqual(1f, ReadingPace.Score(new[] { 15f, 15f, 15f }, new[] { 40, 40, 40 }, false, Cfg()), 1e-4);
        }

        [Test]
        public void ExpectedSpeedIsMiddle()
        {
            // ちょうど目安どおり(1倍)は、0.5倍と2倍の対数のまん中
            Assert.AreEqual(0.5f, ReadingPace.Score(new[] { 5f, 5f, 5f }, new[] { 40, 40, 40 }, false, Cfg()), 1e-3);
        }

        [Test]
        public void MedianIgnoresOneLongPause()
        {
            float s = ReadingPace.Score(new[] { 1f, 1f, 60f }, new[] { 40, 40, 40 }, false, Cfg());
            Assert.AreEqual(0f, s, 1e-4);
        }

        [Test]
        public void SkipIsCapped()
        {
            Assert.AreEqual(0f, ReadingPace.Score(new float[0], new int[0], true, Cfg()));
            Assert.LessOrEqual(ReadingPace.Score(new[] { 15f, 15f }, new[] { 40, 40 }, true, Cfg()), 0.25f);
            Assert.AreEqual(ReadingPace.Unknown, ReadingPace.Score(new float[0], new int[0], false, Cfg()));
        }

        [Test]
        public void KeyFollowsOrder()
        {
            var cfg = Cfg();
            Assert.AreEqual(cfg.readingKeyRoots[0], ReadingPace.KeyFor(0f, cfg));
            Assert.AreEqual(cfg.readingKeyRoots[cfg.readingKeyRoots.Length - 1], ReadingPace.KeyFor(1f, cfg));
            Assert.AreEqual(-1, ReadingPace.KeyFor(ReadingPace.Unknown, cfg));
            cfg.keyFromReading = false;
            Assert.AreEqual(-1, ReadingPace.KeyFor(0.5f, cfg));
        }

        [Test]
        public void ComposerUsesOverrideWithoutChangingMaterials()
        {
            var composer = new MusicComposer();
            var st = new Emotion.EmotionState(0.3f, 0.2f, 0f, 0.6f, 9, 3, 3, 3);
            var mat = DefaultMaterials.Create();
            var a = composer.Compose(st, 123UL, 456UL, Cfg(), mat);
            var b = composer.Compose(st, 123UL, 456UL, Cfg(), mat, 65);
            Assert.AreEqual(65, b.rootMidi);
            Assert.AreEqual(a.bpm, b.bpm);
            Assert.AreEqual(a.mode, b.mode);
        }
    }
}
