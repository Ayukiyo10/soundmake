using System.Collections.Generic;
using System.IO;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Midi;
using EmotionComposer.Music.Synth;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    /// <summary>テスト用に簡単な標準MIDIファイル(フォーマット1)を作る</summary>
    internal sealed class MidiBuilder
    {
        public const int Tpq = 480;
        public const int TicksPerStep = Tpq / 4;
        private readonly List<List<(long tick, int order, byte[] data)>> _tracks = new List<List<(long, int, byte[])>>();
        public bool useRunningStatus;

        public MidiBuilder Track()
        {
            _tracks.Add(new List<(long, int, byte[])>());
            return this;
        }

        /// <summary>16分音符単位で音を追加</summary>
        public MidiBuilder Note(int pitch, int startStep, int lengthSteps, int velocity = 100, int channel = 0)
        {
            var t = _tracks[_tracks.Count - 1];
            long on = startStep * TicksPerStep, off = (startStep + lengthSteps) * TicksPerStep;
            t.Add((on, 1, new[] { (byte)(0x90 | channel), (byte)pitch, (byte)velocity }));
            t.Add((off, 0, new[] { (byte)(0x90 | channel), (byte)pitch, (byte)0 })); // ノートオン+強さ0 = ノートオフ
            return this;
        }

        /// <summary>ティック単位で音を追加(16分音符より短い装飾音のテスト用)</summary>
        public MidiBuilder NoteTicks(int pitch, long startTick, long lengthTicks, int velocity = 100, int channel = 0)
        {
            var t = _tracks[_tracks.Count - 1];
            t.Add((startTick, 1, new[] { (byte)(0x90 | channel), (byte)pitch, (byte)velocity }));
            t.Add((startTick + lengthTicks, 0, new[] { (byte)(0x90 | channel), (byte)pitch, (byte)0 }));
            return this;
        }

        public MidiBuilder TimeSignature(int num, int denPow2)
        {
            _tracks[_tracks.Count - 1].Add((0, -1, new byte[] { 0xFF, 0x58, 0x04, (byte)num, (byte)denPow2, 24, 8 }));
            return this;
        }

        public byte[] Build()
        {
            var ms = new MemoryStream();
            void U32(uint v) { ms.WriteByte((byte)(v >> 24)); ms.WriteByte((byte)(v >> 16)); ms.WriteByte((byte)(v >> 8)); ms.WriteByte((byte)v); }
            void U16(int v) { ms.WriteByte((byte)(v >> 8)); ms.WriteByte((byte)v); }
            ms.Write(new[] { (byte)'M', (byte)'T', (byte)'h', (byte)'d' }, 0, 4);
            U32(6); U16(1); U16(_tracks.Count); U16(Tpq);
            foreach (var t in _tracks)
            {
                t.Sort((a, b) => a.tick != b.tick ? a.tick.CompareTo(b.tick) : a.order.CompareTo(b.order));
                var body = new MemoryStream();
                long prev = 0;
                int running = -1;
                foreach (var e in t)
                {
                    WriteVar(body, e.tick - prev);
                    prev = e.tick;
                    int start = 0;
                    if (useRunningStatus && e.data[0] < 0xF0 && e.data[0] == running) start = 1;
                    body.Write(e.data, start, e.data.Length - start);
                    if (e.data[0] < 0xF0) running = e.data[0];
                }
                WriteVar(body, 0);
                body.Write(new byte[] { 0xFF, 0x2F, 0x00 }, 0, 3);
                ms.Write(new[] { (byte)'M', (byte)'T', (byte)'r', (byte)'k' }, 0, 4);
                U32((uint)body.Length);
                body.Position = 0;
                body.CopyTo(ms);
            }
            return ms.ToArray();
        }

        private static void WriteVar(Stream s, long v)
        {
            var buf = new Stack<byte>();
            buf.Push((byte)(v & 0x7F));
            v >>= 7;
            while (v > 0) { buf.Push((byte)((v & 0x7F) | 0x80)); v >>= 7; }
            while (buf.Count > 0) s.WriteByte(buf.Pop());
        }
    }

    /// <summary>MIDIの解析と素材への変換のテスト</summary>
    public class MidiTests
    {
        private static MidiSong Song(MidiBuilder b) => MidiFile.Parse(b.Build());

        [Test]
        public void ノートの位置と長さを読める()
        {
            var song = Song(new MidiBuilder().Track().Note(60, 0, 4).Note(64, 4, 2, 80));
            Assert.AreEqual(MidiBuilder.Tpq, song.ticksPerQuarter);
            Assert.AreEqual(2, song.notes.Count);
            Assert.AreEqual(60, song.notes[0].pitch);
            Assert.AreEqual(0, song.notes[0].startTick);
            Assert.AreEqual(4 * MidiBuilder.TicksPerStep, song.notes[0].endTick);
            Assert.AreEqual(80, song.notes[1].velocity);
        }

        [Test]
        public void ランニングステータスでも読める()
        {
            var b = new MidiBuilder { useRunningStatus = true }.Track().Note(60, 0, 2).Note(62, 2, 2).Note(64, 4, 2);
            var song = Song(b);
            Assert.AreEqual(3, song.notes.Count);
            Assert.AreEqual(64, song.notes[2].pitch);
        }

        [Test]
        public void MIDIでないファイルはエラーになる()
        {
            Assert.Throws<System.FormatException>(() => MidiFile.Parse(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }));
        }

        [Test]
        public void コード進行を度数と響きに変換する()
        {
            // ハ長調: C → G7 → Am → Fmaj7(各1小節)
            var b = new MidiBuilder().Track();
            foreach (var p in new[] { 48, 52, 55 }) b.Note(p, 0, 16);
            foreach (var p in new[] { 43, 47, 50, 53 }) b.Note(p, 16, 16);
            foreach (var p in new[] { 45, 48, 52 }) b.Note(p, 32, 16);
            foreach (var p in new[] { 41, 45, 48, 52 }) b.Note(p, 48, 16);
            var log = new List<string>();
            var prog = MidiMaterialConverter.ToProgression(Song(b), 0, ScaleMode.Ionian, "テスト", log);
            CollectionAssert.AreEqual(new[] { 0, 4, 5, 3 }, prog.degrees);
            Assert.IsTrue(prog.useOwnScale, "読み込んだ進行は書いたスケールで鳴らす");
            Assert.AreEqual(ScaleMode.Ionian, prog.scale);
            Assert.AreEqual(ChordFlavor.Triad, prog.flavors[0]);
            Assert.AreEqual(ChordFlavor.Seventh, prog.flavors[1]);
            Assert.AreEqual(ChordFlavor.Seventh, prog.flavors[3]);
            Assert.AreEqual(0, log.Count, string.Join("\n", log));
        }

        [Test]
        public void 別のキーで書いた進行も度数になる()
        {
            // ト長調: G → D → Em → C
            var b = new MidiBuilder().Track();
            int[][] chords = { new[] { 43, 47, 50 }, new[] { 50, 54, 57 }, new[] { 52, 55, 59 }, new[] { 48, 52, 55 } };
            for (int i = 0; i < 4; i++) foreach (var p in chords[i]) b.Note(p, i * 16, 16);
            var prog = MidiMaterialConverter.ToProgression(Song(b), 7, ScaleMode.Ionian, "G", new List<string>());
            CollectionAssert.AreEqual(new[] { 0, 4, 5, 3 }, prog.degrees);
        }

        [Test]
        public void sus和音を見分ける()
        {
            var b = new MidiBuilder().Track();
            foreach (var p in new[] { 48, 50, 55 }) b.Note(p, 0, 16);  // Csus2
            foreach (var p in new[] { 48, 53, 55 }) b.Note(p, 16, 16); // Csus4
            var prog = MidiMaterialConverter.ToProgression(Song(b), 0, ScaleMode.Ionian, "sus", new List<string>());
            Assert.AreEqual(ChordFlavor.Sus2, prog.flavors[0]);
            Assert.AreEqual(ChordFlavor.Sus4, prog.flavors[1]);
        }

        [Test]
        public void 一小節に和音が二つあると注意が出る()
        {
            var b = new MidiBuilder().Track();
            foreach (var p in new[] { 48, 52, 55 }) b.Note(p, 0, 8);
            foreach (var p in new[] { 43, 47, 50 }) b.Note(p, 8, 8);
            var log = new List<string>();
            var prog = MidiMaterialConverter.ToProgression(Song(b), 0, ScaleMode.Ionian, "2", log);
            Assert.AreEqual(0, prog.degrees[0], "最初の和音を使う");
            Assert.AreEqual(1, log.Count);
        }

        [Test]
        public void メロディは書いたとおり主音からの半音数になる()
        {
            // ハ長調: E4(0拍) D4 C4 / 2小節目に G4
            var b = new MidiBuilder().Track().Note(64, 0, 4).Note(62, 4, 4).Note(60, 8, 8).Note(67, 16, 16, 64);
            var m = MidiMaterialConverter.ToMelody(Song(b), 0, "mel", new List<string>());
            Assert.AreEqual(MelodyPitchMode.AsWritten, m.pitchMode);
            Assert.AreEqual(2, m.lengthBars);
            Assert.AreEqual(4, m.notes[0].semitone);
            Assert.AreEqual(4, m.notes[0].length);
            Assert.AreEqual(1, m.notes[3].bar);
            Assert.AreEqual(0, m.notes[3].step);
            Assert.AreEqual(7, m.notes[3].semitone);
            Assert.AreEqual(64 / 127f, m.notes[3].velocity, 1e-4f);
        }

        [Test]
        public void ドラムは独自の配置で振り分ける()
        {
            var map = new DrumMap { kick = new[] { 60 }, snare = new[] { 62 }, hat = new[] { 64, 65 } };
            var b = new MidiBuilder().Track()
                .Note(60, 0, 1, 110).Note(60, 8, 1, 70)
                .Note(62, 4, 1, 100).Note(62, 12, 1, 40)
                .Note(64, 2, 1, 80).Note(65, 6, 1, 80)
                .Note(60, 16, 1, 100)    // 2小節目
                .Note(99, 3, 1, 100);    // 配置に無い音
            var log = new List<string>();
            var r = MidiMaterialConverter.ToRhythm(Song(b), map, "drum", log);
            Assert.AreEqual(32, r.kick.Length, "2小節ぶん");
            Assert.AreEqual("x.......o.......x...............", r.kick);
            Assert.AreEqual("....x.......g...", r.snare.Substring(0, 16));
            Assert.AreEqual("..o...o.........", r.hat.Substring(0, 16));
            Assert.AreEqual(1, log.Count, "配置に無い音の注意");
        }

        [Test]
        public void ベースは小節の最初の音からの半音数になる()
        {
            var b = new MidiBuilder().Track()
                .Note(36, 0, 6).Note(43, 8, 6)     // C → G
                .Note(33, 16, 6).Note(40, 24, 6);  // A → E
            var bass = MidiMaterialConverter.ToBass(Song(b), "bass", new List<string>());
            Assert.AreEqual(2, bass.lengthBars);
            CollectionAssert.AreEqual(new[] { 0, 7, 0, 7 }, new[] { bass.notes[0].semitone, bass.notes[1].semitone, bass.notes[2].semitone, bass.notes[3].semitone });
        }

        [Test]
        public void 拍子が4分の4でないと注意が出る()
        {
            var b = new MidiBuilder().Track().TimeSignature(3, 2).Note(60, 0, 4);
            var log = new List<string>();
            MidiMaterialConverter.ToMelody(Song(b), 0, "3/4", log);
            Assert.IsTrue(log.Exists(l => l.Contains("3/4")));
        }

        [TestCase("prog_bright", MidiMaterialKind.Progression)]
        [TestCase("Chords01", MidiMaterialKind.Progression)]
        [TestCase("drum_fast", MidiMaterialKind.Drums)]
        [TestCase("bass_walk", MidiMaterialKind.Bass)]
        [TestCase("mel_sad", MidiMaterialKind.Melody)]
        public void ファイル名から種類を推測する(string name, MidiMaterialKind expected)
        {
            Assert.AreEqual(expected, MidiMaterialConverter.GuessKind(name));
        }
    }

    /// <summary>MIDI素材を鳴らすときの編曲・作曲のテスト</summary>
    public class MidiPlaybackTests
    {
        private sealed class ListSink : INoteSink
        {
            public readonly List<NoteEvent> events = new List<NoteEvent>();
            public void Schedule(in NoteEvent e) => events.Add(e);
        }

        private static float[] Only(MusicLayer layer)
        {
            var g = new float[SongPlan.LayerCount];
            g[(int)layer] = 1f;
            return g;
        }

        private static List<NoteEvent> Render(SongPlan plan, float[] gains, int bars)
        {
            var arr = new Arranger();
            var sink = new ListSink();
            for (long s = 0; s < bars * SongPlan.StepsPerBar; s++) arr.ScheduleStep(plan, s, gains, s * 100.0, 100.0, 48000f, sink);
            return sink.events;
        }

        [Test]
        public void 書いたとおりのメロディはキーだけ移調される()
        {
            var plan = new SongPlan
            {
                rootMidi = 62, // D
                mode = ScaleMode.Phrygian, // スケールが変わっても音程は変えない
                melodyPitchMode = MelodyPitchMode.AsWritten,
                melody = new[] { MotifNote.FromSemitone(0, 0, 4, 4, 0.8f), MotifNote.FromSemitone(0, 4, 11, 4, 0.8f) },
                melodyBars = 1,
            };
            var ev = Render(plan, Only(MusicLayer.Melody), 1);
            Assert.AreEqual(2, ev.Count);
            Assert.AreEqual(66f, ev[0].midi); // D + 長3度
            Assert.AreEqual(73f, ev[1].midi); // D + 長7度
        }

        [Test]
        public void ベース素材は各小節の和音の根音に合わせる()
        {
            var plan = new SongPlan
            {
                rootMidi = 60, mode = ScaleMode.Ionian, progression = new[] { 0, 4 }, bassOctave = -2,
                bassNotes = new[] { MotifNote.FromSemitone(0, 0, 0, 8, 1f), MotifNote.FromSemitone(0, 8, 7, 8, 1f) },
                bassBars = 1,
            };
            var ev = Render(plan, Only(MusicLayer.Bass), 2);
            Assert.AreEqual(4, ev.Count);
            Assert.AreEqual(36f, ev[0].midi); // C
            Assert.AreEqual(43f, ev[1].midi); // C の5度 = G
            Assert.AreEqual(43f, ev[2].midi); // 2小節目は G
            Assert.AreEqual(50f, ev[3].midi); // G の5度 = D
        }

        [Test]
        public void 複数小節のリズムは小節ごとに読む()
        {
            var plan = new SongPlan { kick = "x...............x.x.............", snare = "................" };
            var ev = Render(plan, Only(MusicLayer.Drums), 2);
            Assert.AreEqual(3, ev.Count, "1小節目1回、2小節目2回");
        }

        [Test]
        public void 自分のスケールを持つ進行はValenceに関係なくそのスケールで鳴る()
        {
            var mat = new MaterialSet();
            mat.progressions.Add(new ProgressionMaterial { name = "長調の進行", degrees = new[] { 0, 3, 4, 0 }, useOwnScale = true, scale = ScaleMode.Ionian });
            var bright = new MusicComposer().Compose(new EmotionState(0.9f, 0f, 0f, 0.5f, 9, 3, 3, 3), 1, 1, null, mat);
            Assert.AreEqual(ScaleMode.Ionian, bright.mode, "Valenceが高くてもリディアンにしない");
        }

        [Test]
        public void 合う進行が指定されたメロディはその進行のときに選ばれる()
        {
            var mat = new MaterialSet();
            mat.progressions.Add(new ProgressionMaterial { name = "A", degrees = new[] { 0, 3, 4, 0 } });
            mat.motifs.Add(new MotifMaterial { name = "Aのメロディ", compatibleProgressions = new[] { "A" }, notes = new[] { new MotifNote(0, 0, 0, 4) } });
            mat.motifs.Add(new MotifMaterial { name = "Bのメロディ", compatibleProgressions = new[] { "B" }, notes = new[] { new MotifNote(0, 0, 0, 4) } });
            var s = new EmotionState(0.5f, 0f, 0f, 0.5f, 9, 3, 3, 3);
            for (ulong seed = 1; seed < 20; seed++)
            {
                var plan = new MusicComposer().Compose(s, seed, seed, null, mat);
                StringAssert.Contains("Aのメロディ", plan.description);
            }
        }
    }
}
