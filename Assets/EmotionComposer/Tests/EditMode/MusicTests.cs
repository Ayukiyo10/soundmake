using System.Collections.Generic;
using EmotionComposer.Music;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    /// <summary>スケール・和音の計算のテスト</summary>
    public class MusicTheoryTests
    {
        [Test]
        public void MIDIから周波数()
        {
            Assert.AreEqual(440.0, MusicMath.MidiToFrequency(69), 1e-9);
            Assert.AreEqual(261.6256, MusicMath.MidiToFrequency(60), 1e-3);
        }

        [TestCase(ScaleMode.Ionian, 2, 4)]
        [TestCase(ScaleMode.Aeolian, 2, 3)]
        [TestCase(ScaleMode.Lydian, 3, 6)]
        [TestCase(ScaleMode.Phrygian, 1, 1)]
        [TestCase(ScaleMode.Ionian, 7, 12)]
        [TestCase(ScaleMode.Ionian, -1, -1)]
        [TestCase(ScaleMode.Ionian, -7, -12)]
        public void 度数から半音数(ScaleMode mode, int degree, int expected)
        {
            Assert.AreEqual(expected, MusicTheory.DegreeToSemitones(mode, degree));
        }

        [Test]
        public void ハ長調の和音()
        {
            var n = new int[6];
            Assert.AreEqual(3, MusicTheory.BuildChord(60, ScaleMode.Ionian, 0, ChordFlavor.Triad, n));
            CollectionAssert.AreEqual(new[] { 60, 64, 67 }, Slice(n, 3), "C");
            MusicTheory.BuildChord(60, ScaleMode.Ionian, 5, ChordFlavor.Triad, n);
            CollectionAssert.AreEqual(new[] { 69, 72, 76 }, Slice(n, 3), "Am");
            Assert.AreEqual(4, MusicTheory.BuildChord(60, ScaleMode.Ionian, 4, ChordFlavor.Seventh, n));
            CollectionAssert.AreEqual(new[] { 67, 71, 74, 77 }, Slice(n, 4), "G7");
        }

        [Test]
        public void sus和音は3度を置き換える()
        {
            var n = new int[6];
            MusicTheory.BuildChord(60, ScaleMode.Ionian, 0, ChordFlavor.Sus2, n);
            CollectionAssert.AreEqual(new[] { 60, 62, 67 }, Slice(n, 3));
            MusicTheory.BuildChord(60, ScaleMode.Ionian, 0, ChordFlavor.Sus4, n);
            CollectionAssert.AreEqual(new[] { 60, 65, 67 }, Slice(n, 3));
        }

        private static int[] Slice(int[] a, int n)
        {
            var r = new int[n];
            System.Array.Copy(a, r, n);
            return r;
        }
    }

    /// <summary>音源エンジンのテスト(Unityのオーディオを使わずに直接 Render する)</summary>
    public class SynthEngineTests
    {
        private const float Sr = 48000f;

        private static SynthEngine NewEngine()
        {
            var e = new SynthEngine(Sr, 32);
            e.SetPatches(DefaultInstruments.Create());
            e.MasterGain = 1f;
            e.SetDelay(0.3f, 0f, 0f); // テストではディレイを切る
            return e;
        }

        private static float Peak(float[] d, int from, int to)
        {
            float p = 0f;
            for (int i = from; i < to; i++) p = System.Math.Max(p, System.Math.Abs(d[i]));
            return p;
        }

        [Test]
        public void 予約がなければ無音()
        {
            var e = NewEngine();
            var buf = new float[1024 * 2];
            e.Render(buf, 2, 0);
            Assert.AreEqual(0f, Peak(buf, 0, buf.Length));
        }

        [Test]
        public void 予約したサンプル位置から鳴り始める()
        {
            var e = NewEngine();
            const int frames = 1024;
            const int startAt = 300;
            e.Schedule(new NoteEvent { startSample = startAt, durationSamples = 4000, patch = (int)InstrumentId.Lead, midi = 69, velocity = 1f });
            var buf = new float[frames * 2];
            e.Render(buf, 2, 0);
            Assert.AreEqual(0f, Peak(buf, 0, startAt * 2), "予約位置より前は無音");
            Assert.Greater(Peak(buf, startAt * 2, buf.Length), 0f, "予約位置から音が出る");
        }

        [Test]
        public void 先の時刻の予約は次のブロックまで待つ()
        {
            var e = NewEngine();
            e.Schedule(new NoteEvent { startSample = 5000, durationSamples = 2000, patch = (int)InstrumentId.Piano, midi = 60, velocity = 1f });
            var buf = new float[1024 * 2];
            e.Render(buf, 2, 0);
            Assert.AreEqual(0f, Peak(buf, 0, buf.Length));
            for (long t = 1024; t < 6144; t += 1024) e.Render(buf, 2, t);
            Assert.Greater(Peak(buf, 0, buf.Length), 0f);
        }

        [Test]
        public void 全音色で値がNaNや範囲外にならない()
        {
            var e = NewEngine();
            int patchCount = DefaultInstruments.Create().Count;
            for (int p = 0; p < patchCount; p++)
            {
                for (int k = 0; k < 4; k++)
                    e.Schedule(new NoteEvent { startSample = k * 100, durationSamples = 20000, patch = p, midi = 36 + k * 12, velocity = 1f });
            }
            var buf = new float[2048 * 2];
            for (long t = 0; t < Sr; t += 2048)
            {
                e.Render(buf, 2, t);
                for (int i = 0; i < buf.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(buf[i]) || float.IsInfinity(buf[i]), $"patch NaN at {t + i / 2}");
                    Assert.LessOrEqual(System.Math.Abs(buf[i]), 1f);
                }
            }
        }

        [Test]
        public void StopAllで音が消える()
        {
            var e = NewEngine();
            e.Schedule(new NoteEvent { startSample = 0, durationSamples = 480000, patch = (int)InstrumentId.Pad, midi = 60, velocity = 1f });
            var buf = new float[2048 * 2];
            for (long t = 0; t < 48000; t += 2048) e.Render(buf, 2, t);
            Assert.Greater(Peak(buf, 0, buf.Length), 0f);
            e.StopAll();
            for (long t = 48000; t < 48000 * 4; t += 2048) e.Render(buf, 2, t);
            Assert.Less(Peak(buf, 0, buf.Length), 0.001f);
        }

        [Test]
        public void ボイス数を超えても落ちない()
        {
            var e = NewEngine(); // 32ボイス
            for (int i = 0; i < 100; i++)
                e.Schedule(new NoteEvent { startSample = 0, durationSamples = 10000, patch = (int)InstrumentId.Pluck, midi = 40 + i % 40, velocity = 0.5f });
            var buf = new float[1024 * 2];
            Assert.DoesNotThrow(() => e.Render(buf, 2, 0));
        }

        [Test]
        public void モノラルと多チャンネルにも書き出せる()
        {
            var e = NewEngine();
            e.Schedule(new NoteEvent { startSample = 0, durationSamples = 4000, patch = (int)InstrumentId.Lead, midi = 69, velocity = 1f });
            var mono = new float[512];
            e.Render(mono, 1, 0);
            Assert.Greater(Peak(mono, 0, mono.Length), 0f);
            var six = new float[512 * 6];
            Assert.DoesNotThrow(() => e.Render(six, 6, 512));
        }
    }

    /// <summary>編曲(ステップ→発音)のテスト</summary>
    public class ArrangerTests
    {
        private sealed class ListSink : INoteSink
        {
            public readonly List<NoteEvent> events = new List<NoteEvent>();
            public void Schedule(in NoteEvent e) => events.Add(e);
        }

        private static List<NoteEvent> RenderBars(SongPlan plan, float[] gains, int bars)
        {
            var arr = new Arranger();
            var sink = new ListSink();
            double sps = plan.StepSeconds * 48000.0;
            for (long s = 0; s < bars * SongPlan.StepsPerBar; s++)
                arr.ScheduleStep(plan, s, gains, s * sps, sps, 48000f, sink);
            return sink.events;
        }

        private static float[] Gains(int layers)
        {
            var g = new float[SongPlan.LayerCount];
            for (int i = 0; i < layers; i++) g[i] = 1f;
            return g;
        }

        [Test]
        public void 層が0なら何も鳴らない()
        {
            Assert.AreEqual(0, RenderBars(DemoSong.Create(), Gains(0), 4).Count);
        }

        [Test]
        public void 層を増やすと音数が増える()
        {
            int prev = 0;
            for (int n = 1; n <= SongPlan.LayerCount; n++)
            {
                int count = RenderBars(DemoSong.Create(), Gains(n), 4).Count;
                Assert.Greater(count, prev, $"{n}層目で音が増える");
                prev = count;
            }
        }

        [Test]
        public void パッドだけなら小節頭に和音が鳴る()
        {
            var plan = DemoSong.Create();
            var ev = RenderBars(plan, Gains(1), 1);
            Assert.AreEqual(3, ev.Count, "C の三和音");
            foreach (var e in ev)
            {
                Assert.AreEqual(0, e.startSample);
                Assert.AreEqual((int)plan.padPatch, e.patch);
            }
        }

        [Test]
        public void 同じプランなら毎回同じ発音になる()
        {
            var plan = DemoSong.Create();
            plan.humanizeMs = 15f;
            var a = RenderBars(plan, Gains(9), 4);
            var b = RenderBars(plan, Gains(9), 4);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].startSample, b[i].startSample);
                Assert.AreEqual(a[i].midi, b[i].midi);
            }
        }

        [Test]
        public void 途中から入ったパッドは小節の残りだけ鳴る()
        {
            var plan = DemoSong.Create();
            var arr = new Arranger();
            var sink = new ListSink();
            double sps = 1000;
            arr.ScheduleStep(plan, 4, Gains(1), 4 * sps, sps, 48000f, sink, 1 << (int)MusicLayer.Pad);
            Assert.AreEqual(3, sink.events.Count);
            Assert.LessOrEqual(sink.events[0].durationSamples, 12 * sps);
        }
    }
}
