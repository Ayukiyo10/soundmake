using System;
using EmotionComposer.Music.Synth;

namespace EmotionComposer.Music.Composition
{
    /// <summary>発音の受け取り先(リアルタイムでは SynthEngine、テストやWAV書き出しでは別のもの)</summary>
    public interface INoteSink
    {
        void Schedule(in NoteEvent e);
    }

    /// <summary>
    /// SongPlan を16分音符1つずつ NoteEvent に変換する(UnityEngine非依存)。
    /// 層ごとの音量(layerGains)が 0 の層は鳴らさない。
    /// メインスレッドで使う(オーディオスレッドでは使わない)。
    /// </summary>
    public sealed class Arranger
    {
        private readonly int[] _chord = new int[10];
        private readonly DeterministicRandom _rng = new DeterministicRandom(1);

        /// <param name="step">曲の頭からの16分音符の通し番号</param>
        /// <param name="stepStartSample">このステップが始まる絶対サンプル位置</param>
        /// <param name="samplesPerStep">16分音符1つのサンプル数</param>
        /// <param name="enteredMask">このステップで新しく加わった層のビット(小節の途中から入った長い音を鳴らすため)</param>
        public void ScheduleStep(SongPlan plan, long step, float[] layerGains, double stepStartSample,
            double samplesPerStep, float sampleRate, INoteSink sink, int enteredMask = 0)
        {
            int bar = (int)(step / SongPlan.StepsPerBar);
            int s = (int)(step % SongPlan.StepsPerBar);
            int loopBar = bar % plan.BarsPerLoop;
            int chordDegree, chordCount, bassRoot, chordStart = 0, chordEnd = SongPlan.StepsPerBar;
            bool written = plan.writtenChords != null && plan.writtenChords.Length >= plan.BarsPerLoop * 2;
            if (written)
            {
                // 書いたとおりの和音(半小節ごと)。3拍目で変わるなら、前半は2拍目まで・後半は3拍目から
                var w1 = plan.writtenChords[loopBar * 2];
                var w2 = plan.writtenChords[loopBar * 2 + 1];
                bool changes = w2 != null && !ReferenceEquals(w1, w2) && !w2.SameNotes(w1);
                bool second = changes && s >= SongPlan.StepsPerBar / 2;
                var wc = second ? w2 : w1;
                if (changes)
                {
                    if (second) chordStart = SongPlan.StepsPerBar / 2;
                    else chordEnd = SongPlan.StepsPerBar / 2;
                }
                chordDegree = wc.degree;
                chordCount = BuildWritten(plan, wc, _chord);
                bassRoot = plan.rootMidi + plan.bassOctave * 12 + Mod12(wc.Bass);
            }
            else
            {
                chordDegree = plan.progression[loopBar];
                var flavor = plan.flavors != null && loopBar < plan.flavors.Length ? plan.flavors[loopBar] : ChordFlavor.Triad;
                chordCount = MusicTheory.BuildChord(plan.rootMidi + plan.padOctave * 12, plan.mode, chordDegree, flavor, _chord);
                bassRoot = MusicTheory.DegreeToMidi(plan.rootMidi + plan.bassOctave * 12, plan.mode, chordDegree);
            }

            // ステップごとに乱数を作り直す(同じ plan・同じステップなら毎回同じ結果)
            _rng.Reseed(plan.seed ^ ((ulong)(step + 1) * 0x9E3779B97F4A7C15UL));

            var ctx = new StepContext
            {
                plan = plan, gains = layerGains, sink = sink, sampleRate = sampleRate,
                stepStart = stepStartSample, samplesPerStep = samplesPerStep,
                stepInBar = s, bar = bar, loopBar = loopBar, chordDegree = chordDegree, chordCount = chordCount,
                entered = enteredMask, written = written, bassRoot = bassRoot, chordStart = chordStart, chordEnd = chordEnd,
            };

            // swing: 裏の16分(奇数ステップ)を少し遅らせる
            if ((s & 1) == 1) ctx.stepStart += plan.swing * samplesPerStep;

            Pad(ref ctx);
            Bass(ref ctx);
            Drums(ref ctx);
            Melody(ref ctx);
            Arpeggio(ref ctx);
            HiHat(ref ctx);
            Counter(ref ctx);
            HighPad(ref ctx);
            Finish(ref ctx);
        }

        /// <summary>
        /// 曲の終わりに、主和音(I)を長く鳴らして締めくくる。startSample から鳴らす。
        /// </summary>
        public void ScheduleEnding(SongPlan plan, double startSample, double samplesPerStep, float sampleRate, INoteSink sink, int lengthSteps = 32)
        {
            int count = MusicTheory.BuildChord(plan.rootMidi + plan.padOctave * 12, plan.mode, 0, ChordFlavor.Triad, _chord);
            var ctx = new StepContext
            {
                plan = plan, gains = null, sink = sink, sampleRate = sampleRate,
                stepStart = startSample, samplesPerStep = samplesPerStep, chordCount = count,
            };
            for (int i = 0; i < count; i++)
            {
                Emit(ref ctx, plan.padPatch, _chord[i], 0.55f, lengthSteps, 1.0, false);
                Emit(ref ctx, plan.highPadPatch, _chord[i] + 12, 0.35f, lengthSteps, 1.0, false);
            }
            int bassRoot = MusicTheory.DegreeToMidi(plan.rootMidi + plan.bassOctave * 12, plan.mode, 0);
            Emit(ref ctx, plan.bassPatch, bassRoot, plan.bassVelocity, lengthSteps, 1.0, false);
            Emit(ref ctx, InstrumentId.Kick, 33, 0.9f, 2, 1.0, false);
            Emit(ref ctx, InstrumentId.Crash, 70, 0.7f, 8, 1.0, false);
            Emit(ref ctx, plan.counterPatch, _chord[0] + 24, 0.4f, lengthSteps, 1.0, false);
        }

        private struct StepContext
        {
            public SongPlan plan;
            public float[] gains;
            public INoteSink sink;
            public float sampleRate;
            public double stepStart, samplesPerStep;
            public int stepInBar, bar, loopBar, chordDegree, chordCount;
            public int entered;
            /// <summary>書いたとおりの和音で鳴らしているか</summary>
            public bool written;
            /// <summary>今の和音のベースの音(MIDI)</summary>
            public int bassRoot;
            /// <summary>今の和音が始まる/終わるステップ(小節内。半小節で変わるときは 0〜8 か 8〜16)</summary>
            public int chordStart, chordEnd;

            public bool Entered(MusicLayer l) => (entered & (1 << (int)l)) != 0;
        }

        // ------------------------------------------------------------------
        // 層ごとの生成
        // ------------------------------------------------------------------

        private void Pad(ref StepContext c)
        {
            if (c.stepInBar != c.chordStart && !c.Entered(MusicLayer.Pad)) return;
            float g = Gain(c, MusicLayer.Pad);
            if (g <= 0f) return;
            int len = c.chordEnd - c.stepInBar; // 途中から入ったら和音の終わりまで
            for (int i = 0; i < c.chordCount; i++)
            {
                Emit(ref c, c.plan.padPatch, _chord[i], 0.5f * g, len, 0.98, false);
            }
        }

        private void Bass(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.Bass);
            if (g <= 0f) return;
            int root = c.bassRoot;

            // ベース素材(MIDIなど)がある場合:和音の根音からの半音数で鳴らす
            if (c.plan.bassNotes != null && c.plan.bassNotes.Length > 0)
            {
                int bBar = c.bar % Math.Max(1, c.plan.bassBars);
                for (int i = 0; i < c.plan.bassNotes.Length; i++)
                {
                    var n = c.plan.bassNotes[i];
                    if (n.bar != bBar || n.step != c.stepInBar) continue;
                    int blen = c.written ? Math.Max(1, Math.Min(n.length, c.chordEnd - c.stepInBar)) : Math.Max(1, n.length);
                    Emit(ref c, c.plan.bassPatch, root + n.semitone, n.velocity * c.plan.bassVelocity * g, blen, 0.92, true);
                }
                return;
            }

            char ch = PatternAt(c.plan.bass, c.bar, c.stepInBar);
            // 3拍目で和音が変わるのにパターンに音がなければ、新しい和音のベースを鳴らす
            if (ch == '.' && c.written && c.stepInBar == c.chordStart && c.chordStart > 0) ch = 'x';
            if (ch == '.') return;
            int midi = ch == 'f'
                ? (c.written ? root + 7 : MusicTheory.DegreeToMidi(c.plan.rootMidi + c.plan.bassOctave * 12, c.plan.mode, c.chordDegree + 4))
                : ch == 'o' ? root + 12 : root;
            int len = Math.Min(DistanceToNext(c.plan.bass, c.bar, c.stepInBar), c.chordEnd - c.stepInBar);
            Emit(ref c, c.plan.bassPatch, midi, c.plan.bassVelocity * g, len, 0.9, true);
        }

        private void Drums(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.Drums);
            if (g <= 0f) return;
            float vk = HitVelocity(PatternAt(c.plan.kick, c.bar, c.stepInBar));
            if (vk > 0f) Emit(ref c, InstrumentId.Kick, 33, vk * g, 2, 1.0, false);
            float vs = HitVelocity(PatternAt(c.plan.snare, c.bar, c.stepInBar));
            if (vs > 0f) Emit(ref c, InstrumentId.Snare, 50, vs * 0.9f * g, 2, 1.0, true);
        }

        private void Melody(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.Melody);
            if (g <= 0f || c.plan.melody == null) return;
            int baseMidi = c.plan.rootMidi + c.plan.melodyOctave * 12;
            int mBars = c.plan.melodyBars > 0 ? c.plan.melodyBars : c.plan.BarsPerLoop;
            int mBar = c.bar % mBars;
            bool asWritten = c.plan.melodyPitchMode == MelodyPitchMode.AsWritten;
            for (int i = 0; i < c.plan.melody.Length; i++)
            {
                var m = c.plan.melody[i];
                if (m.bar != mBar || m.step != c.stepInBar) continue;
                // 書いたとおり:主音からの半音数(MIDIの音域を保つため、標準の melodyOctave=1 を基準にずらす)
                int midi = asWritten
                    ? c.plan.rootMidi + (c.plan.melodyOctave - 1) * 12 + m.semitone
                    : MusicTheory.DegreeToMidi(baseMidi, c.plan.mode, c.chordDegree + m.degree);
                Emit(ref c, c.plan.melodyPatch, midi, m.velocity * g, Math.Max(1, m.length), 0.92, true);
            }
        }

        private void Arpeggio(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.Arpeggio);
            int rate = Math.Max(1, c.plan.arpRate);
            if (g <= 0f || c.stepInBar % rate != 0 || c.chordCount == 0) return;
            // 上がって下がる形(1-3-5-8-5-3…)
            int idx = (c.stepInBar / rate) % (c.chordCount * 2 - 2 > 0 ? c.chordCount * 2 - 2 : 1);
            if (idx >= c.chordCount) idx = c.chordCount * 2 - 2 - idx;
            int midi = c.written ? Lift(c, _chord[idx]) : _chord[idx] + 12;
            float accent = c.stepInBar % 4 == 0 ? 1f : 0.75f;
            Emit(ref c, c.plan.arpPatch, midi, 0.42f * accent * g, rate, 0.8, true);
        }

        private void HiHat(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.HiHat);
            if (g <= 0f) return;
            float v = HitVelocity(PatternAt(c.plan.hat, c.bar, c.stepInBar));
            if (v > 0f) Emit(ref c, InstrumentId.HiHat, 80, v * g, 1, 1.0, true);
        }

        private void Counter(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.Counter);
            bool onHalf = c.stepInBar == 0 || c.stepInBar == 8;
            if (g <= 0f || (!onHalf && !c.Entered(MusicLayer.Counter)) || c.chordCount < 2) return;
            // 2分音符で和音の3度と5度を交互に、高めの音域で
            int tone = c.stepInBar < 8 ? _chord[1] : _chord[Math.Min(2, c.chordCount - 1)];
            Emit(ref c, c.plan.counterPatch, c.written ? Lift(c, tone) : tone + 12, 0.35f * g, 8 - (c.stepInBar % 8), 0.95, true);
        }

        private void HighPad(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.HighPad);
            if (g <= 0f || (c.stepInBar != c.chordStart && !c.Entered(MusicLayer.HighPad))) return;
            int len = c.chordEnd - c.stepInBar;
            for (int i = 1; i < c.chordCount; i++)
            {
                Emit(ref c, c.plan.highPadPatch, c.written ? Lift(c, _chord[i]) : _chord[i] + 12, 0.4f * g, len, 0.98, false);
            }
        }

        private void Finish(ref StepContext c)
        {
            float g = Gain(c, MusicLayer.Finish);
            if (g <= 0f) return;
            // ループの頭でクラッシュ
            if (c.loopBar == 0 && c.stepInBar == 0) Emit(ref c, InstrumentId.Crash, 70, 0.8f * g, 8, 1.0, false);
            // ループ最後の小節の4拍目でスネアのフィル(だんだん強く)
            if (c.loopBar == c.plan.BarsPerLoop - 1 && c.stepInBar >= 12)
            {
                float v = 0.35f + 0.15f * (c.stepInBar - 12);
                Emit(ref c, InstrumentId.Snare, 50, v * g, 1, 1.0, true);
            }
        }

        // ------------------------------------------------------------------
        // 共通
        // ------------------------------------------------------------------

        private void Emit(ref StepContext c, InstrumentId patch, int midi, float velocity, int lengthSteps, double gate, bool humanize)
        {
            double start = c.stepStart;
            if (humanize && c.plan.humanizeMs > 0f)
            {
                start += _rng.Range(-1f, 1f) * c.plan.humanizeMs * 0.001 * c.sampleRate;
            }
            var e = new NoteEvent
            {
                startSample = (long)Math.Round(start),
                durationSamples = (int)Math.Max(1.0, lengthSteps * c.samplesPerStep * gate),
                patch = (int)patch,
                midi = midi,
                velocity = Math.Min(1f, velocity * c.plan.velocityScale),
            };
            c.sink.Schedule(e);
        }

        /// <summary>
        /// 書いた和音のうち、パッドで鳴らす音の始まり。
        /// 一番低い音(ベース)が上でも重ねて書かれているときは、ベースの層に任せてパッドからは外す
        /// </summary>
        public static int UpperStart(WrittenChord wc)
        {
            if (wc?.notes == null || wc.notes.Length < 3) return 0;
            int bassPc = Mod12(wc.notes[0]);
            for (int i = 1; i < wc.notes.Length; i++) if (Mod12(wc.notes[i]) == bassPc) return 1;
            return 0;
        }

        /// <summary>書いた和音をパッドの音域の MIDI 番号にする。返り値は音の数</summary>
        private static int BuildWritten(SongPlan plan, WrittenChord wc, int[] dst)
        {
            if (wc?.notes == null || wc.notes.Length == 0) return 0;
            int baseMidi = plan.rootMidi + plan.padOctave * 12 + plan.writtenShift;
            int n = 0;
            for (int i = UpperStart(wc); i < wc.notes.Length && n < dst.Length; i++)
            {
                dst[n++] = Clamp(baseMidi + wc.notes[i], 24, 108);
            }
            return n;
        }

        /// <summary>アルペジオ・対旋律・高いパッド用:主音の1オクターブ上より低い音を持ち上げる</summary>
        private static int Lift(in StepContext c, int midi)
        {
            int floor = c.plan.rootMidi + 12;
            while (midi < floor) midi += 12;
            return midi;
        }

        private static int Mod12(int x) => ((x % 12) + 12) % 12;
        private static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        private static float Gain(in StepContext c, MusicLayer layer)
        {
            int i = (int)layer;
            return c.gains != null && i < c.gains.Length ? c.gains[i] : 0f;
        }

        /// <summary>16文字=1小節。16×n文字なら n 小節のパターンとして小節ごとに読む</summary>
        private static char PatternAt(string pattern, int bar, int step)
        {
            if (string.IsNullOrEmpty(pattern)) return '.';
            long idx = (long)bar * SongPlan.StepsPerBar + step;
            return pattern[(int)(idx % pattern.Length)];
        }

        private static float HitVelocity(char ch)
        {
            switch (ch)
            {
                case 'x': return 1f;
                case 'o': return 0.65f;
                case 'g': return 0.3f;
                default: return 0f;
            }
        }

        /// <summary>次に音がある位置までの長さ(小節末で打ち切り)</summary>
        private static int DistanceToNext(string pattern, int bar, int step)
        {
            int len = 1;
            for (int i = step + 1; i < SongPlan.StepsPerBar; i++, len++)
            {
                if (PatternAt(pattern, bar, i) != '.') break;
            }
            return len;
        }
    }
}
