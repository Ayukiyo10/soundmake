using System.Collections.Generic;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Midi;
using EmotionComposer.Music.Synth;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    /// <summary>コード進行を「書いたとおり」(半小節単位)で読み込み・鳴らすテスト</summary>
    public class WrittenProgressionTests
    {
        private const int Bar = SongPlan.StepsPerBar;

        private static ProgressionMaterial Convert(MidiBuilder b, int tonicPc = 0, ScaleMode scale = ScaleMode.Ionian, List<string> log = null) =>
            MidiMaterialConverter.ToProgressionAsWritten(MidiFile.Parse(b.Build()), tonicPc, scale, "テスト", log ?? new List<string>());

        private static MidiBuilder Chord(MidiBuilder b, int startStep, int length, params int[] pitches)
        {
            foreach (int p in pitches) b.Note(p, startStep, length);
            return b;
        }

        private static bool HasPc(WrittenChord c, int pc)
        {
            foreach (int n in c.notes) if (((n % 12) + 12) % 12 == pc) return true;
            return false;
        }

        /// <summary>6511 のような借りてきた和音・分数コード・3拍目の変化(Am | Gm | Cm/E♭ | Csus4 → G7)</summary>
        private static MidiBuilder Borrowed()
        {
            var b = new MidiBuilder().Track();
            Chord(b, 0, Bar, 57, 69, 72, 76);             // Am
            Chord(b, Bar, Bar, 55, 67, 70, 74);           // Gm (B♭)
            Chord(b, Bar * 2, Bar, 51, 63, 67, 72);       // Cm/E♭
            Chord(b, Bar * 3, 8, 48, 65, 67, 72);         // Csus4
            Chord(b, Bar * 3 + 8, 8, 55, 62, 65, 67, 71); // G7
            return b;
        }

        [Test]
        public void BorrowedChordsAreKeptAsWritten()
        {
            var log = new List<string>();
            var p = Convert(Borrowed(), 0, ScaleMode.Ionian, log);
            Assert.IsTrue(p.asWritten);
            Assert.IsTrue(p.useOwnScale);
            Assert.AreEqual(4, p.degrees.Length);
            Assert.AreEqual(8, p.chords.Length);
            Assert.AreEqual("Am", p.chords[0].label);
            Assert.AreEqual("Gm", p.chords[2].label);
            Assert.IsTrue(HasPc(p.chords[2], 10), "Gm の B♭ が残っている");
            Assert.AreEqual("Cm/E♭", p.chords[4].label);
            Assert.AreEqual(3, ((p.chords[4].Bass % 12) + 12) % 12, "ベースは E♭");
            // 4小節目は3拍目で変わる
            Assert.AreEqual("Csus4", p.chords[6].label);
            Assert.AreEqual("G7", p.chords[7].label);
            Assert.IsTrue(p.chords[0].SameNotes(p.chords[1]), "変わらない小節は前半と後半が同じ");
            Assert.IsTrue(log.Exists(l => l.Contains("4小節目") && l.Contains("3拍目")));
        }

        [Test]
        public void GraceNotesAreIgnoredAndAnticipationGoesToNextBar()
        {
            var b = new MidiBuilder().Track();
            b.NoteTicks(47, 0, 30);              // B2 の装飾音(16分音符より短い)
            b.Note(48, 0, 8);                     // C3
            Chord(b, 2, 12, 60, 64, 67);          // C E G
            Chord(b, 15, 1, 67, 71, 74);          // 先取りの G B D
            b.Note(55, Bar, 8);                   // G3
            Chord(b, Bar + 2, 12, 67, 71, 74);    // G B D
            var log = new List<string>();
            var p = Convert(b, 0, ScaleMode.Ionian, log);
            Assert.AreEqual(-12, p.chords[0].Bass, "装飾音 B2 ではなく C3 がベース");
            Assert.IsFalse(HasPc(p.chords[0], 11), "先取りの B は1小節目に入らない");
            Assert.IsFalse(HasPc(p.chords[0], 2), "先取りの D は1小節目に入らない");
            Assert.AreEqual("C", p.chords[0].label);
            Assert.AreEqual("G", p.chords[2].label);
            Assert.IsTrue(log.Exists(l => l.Contains("装飾音")));
            Assert.IsTrue(log.Exists(l => l.Contains("先取り")));
        }

        [Test]
        public void RepeatedStabsAndArpeggiosAreOneChord()
        {
            var b = new MidiBuilder().Track();
            // 1小節目:ベースと和音の刻み(3拍目にベースを打ち直す)
            b.Note(53, 0, 2).Note(53, 8, 2);
            Chord(b, 2, 2, 65, 69, 72, 76);
            Chord(b, 10, 2, 65, 69, 72, 76);
            // 2小節目:4分音符の分散和音
            b.Note(57, Bar, 4).Note(69, Bar + 4, 4).Note(72, Bar + 8, 4).Note(76, Bar + 12, 4);
            var p = Convert(b);
            Assert.IsTrue(p.chords[0].SameNotes(p.chords[1]), "刻みは3拍目で分けない");
            Assert.AreEqual("Fmaj7", p.chords[0].label);
            Assert.IsTrue(p.chords[2].SameNotes(p.chords[3]), "分散和音は3拍目で分けない");
            Assert.AreEqual("Am", p.chords[2].label);
        }

        [Test]
        public void HeldChordContinuesIntoNextBar()
        {
            var b = new MidiBuilder().Track();
            Chord(b, 0, Bar * 2, 48, 64, 67, 72); // C を2小節
            Chord(b, Bar * 2, Bar * 2, 53, 65, 69, 72); // F を2小節
            var p = Convert(b);
            Assert.AreEqual(4, p.degrees.Length);
            Assert.IsTrue(p.chords[2].SameNotes(p.chords[0]));
            Assert.AreEqual("F", p.chords[4].label);
            Assert.IsTrue(p.chords[6].SameNotes(p.chords[4]));
        }

        [Test]
        public void SharpKeysUseSharpNames()
        {
            var b = new MidiBuilder().Track();
            Chord(b, 0, Bar, 56, 68, 71, 75, 78); // G#m7
            Chord(b, Bar, Bar, 55, 67, 71, 74);   // G
            var p = Convert(b, 7, ScaleMode.Mixolydian);
            Assert.AreEqual("G#m7", p.chords[0].label);
        }

        [Test]
        public void ArrangerPlaysWrittenChordsAndChangesAtBeatThree()
        {
            var prog = Convert(Borrowed());
            var plan = new SongPlan
            {
                rootMidi = 60,
                progression = (int[])prog.degrees.Clone(),
                flavors = (ChordFlavor[])prog.flavors.Clone(),
                writtenChords = prog.chords,
                writtenShift = MusicComposer.WrittenShift(prog.chords),
                humanizeMs = 0f,
            };
            var gains = new float[SongPlan.LayerCount];
            gains[(int)MusicLayer.Pad] = 1f;
            gains[(int)MusicLayer.Bass] = 1f;
            var sink = new Sink();
            var arr = new Arranger();
            for (long s = 0; s < 4 * Bar; s++) arr.ScheduleStep(plan, s, gains, s * 100.0, 100.0, 48000f, sink);

            // 2小節目(Gm)のパッドに B♭ がある
            Assert.IsTrue(sink.Events.Exists(e => e.patch == (int)plan.padPatch && e.startSample == Bar * 100 && ((int)e.midi) % 12 == 10));
            // 4小節目:パッドは頭と3拍目に鳴り、前半の音は3拍目までで切れる
            var padBar4 = sink.Events.FindAll(e => e.patch == (int)plan.padPatch && e.startSample >= 3 * Bar * 100);
            Assert.IsTrue(padBar4.Exists(e => e.startSample == 3 * Bar * 100));
            Assert.IsTrue(padBar4.Exists(e => e.startSample == (3 * Bar + 8) * 100));
            foreach (var e in padBar4) Assert.LessOrEqual(e.durationSamples, 8 * 100);
            // 3拍目からのベースは G
            Assert.IsTrue(sink.Events.Exists(e => e.patch == (int)plan.bassPatch && e.startSample == (3 * Bar + 8) * 100 && ((int)e.midi) % 12 == 7));
            // 3小節目のベースは E♭(分数コード)
            Assert.IsTrue(sink.Events.Exists(e => e.patch == (int)plan.bassPatch && e.startSample == 2 * Bar * 100 && ((int)e.midi) % 12 == 3));
        }

        [Test]
        public void ComposerUsesWrittenChords()
        {
            var mat = DefaultMaterials.Create();
            var prog = Convert(Borrowed());
            mat.progressions = new List<ProgressionMaterial> { prog };
            var plan = new MusicComposer().Compose(new EmotionState(0.2f, 0.1f, 0f, 0.9f, 9, 3, 3, 3), 1, 2, new ComposerSettings(), mat);
            Assert.IsNotNull(plan.writtenChords);
            Assert.AreEqual(8, plan.writtenChords.Length);
            Assert.AreEqual(ScaleMode.Ionian, plan.mode);
            StringAssert.Contains("書いたまま", plan.description);
            // 確信度が高くても、書いた最後の和音は V7 に置き換えない
            Assert.AreEqual(prog.degrees[3], plan.progression[3]);
            Assert.AreEqual(0, plan.writtenShift % 12);
        }

        [Test]
        public void ChordNames()
        {
            Assert.AreEqual("Cmaj7", ChordNamer.Name(new[] { 0, 4, 7, 11 }));
            Assert.AreEqual("Am7", ChordNamer.Name(new[] { 57, 67, 72, 76 }));
            Assert.AreEqual("C6", ChordNamer.Name(new[] { 48, 64, 67, 69 }));
            Assert.AreEqual("F7", ChordNamer.Name(new[] { 53, 65, 69, 72, 75 }));
            Assert.AreEqual("E♭", ChordNamer.Name(new[] { 3, 7, 10 }));
            Assert.AreEqual("D#", ChordNamer.Name(new[] { 3, 7, 10 }, 0, true));
        }

        private sealed class Sink : INoteSink
        {
            public readonly List<NoteEvent> Events = new List<NoteEvent>();
            public void Schedule(in NoteEvent e) => Events.Add(e);
        }
    }
}
