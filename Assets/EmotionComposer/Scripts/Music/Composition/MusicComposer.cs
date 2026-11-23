using System;
using System.Collections.Generic;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Synth;

namespace EmotionComposer.Music.Composition
{
    /// <summary>感情→音楽パラメータの調整値(ComposerConfig で Inspector から編集)</summary>
    [Serializable]
    public sealed class ComposerSettings
    {
        // ---- Arousal → テンポ・強さ ----
        public float minBpm = 64f;
        public float maxBpm = 156f;
        public float minVelocity = 0.55f;
        public float maxVelocity = 1f;
        /// <summary>
        /// 覚醒度による音量差の補正(覚醒度 1 あたりの dB)。
        /// 激しい曲ほど音数・強さで大きくなるので、その分を少し下げ、穏やかな曲を少し上げる。0 で補正なし
        /// </summary>
        public float arousalLoudnessCompDb = 3.5f;
        /// <summary>Arousal が低いときに足す跳ね(シャッフル)の最大量</summary>
        public float maxSwing = 0.12f;

        // ---- Valence → スケール(この値以上ならそのスケール) ----
        public float lydianAbove = 0.5f;
        public float ionianAbove = 0.15f;
        public float dorianAbove = -0.15f;
        public float aeolianAbove = -0.5f;
        // それ未満は Phrygian

        /// <summary>キー(主音のMIDI番号)の候補。最初の回答から決まる(会話の読み方で決めないとき)</summary>
        public int[] keyRoots = { 60, 62, 63, 65, 67, 57 };

        // ---- 会話の読み方 → キー ----
        /// <summary>質問の前の会話の読み方(せっかち〜じっくり)でキーを決めるか</summary>
        public bool keyFromReading = true;
        /// <summary>読み方で選ぶキー(主音のMIDI番号)を、せっかち → じっくり の順に。初期値は D, G, A, C, F, E♭</summary>
        public int[] readingKeyRoots = { 62, 67, 57, 60, 65, 63 };
        /// <summary>読むのにかかる目安(1秒あたりの文字数)</summary>
        public float readingCharsPerSecond = 8f;
        /// <summary>目安の時間のこの倍以下で進める人を、いちばんせっかちとする</summary>
        public float readingFastRatio = 0.5f;
        /// <summary>目安の時間のこの倍以上かける人を、いちばんじっくりとする</summary>
        public float readingSlowRatio = 2f;

        // ---- Dominance → 音域・音色 ----
        public float dominanceThreshold = 0.3f;

        // ---- 確信度 → 響きの安定度・ゆらぎ ----
        /// <summary>確信度0のとき、各和音を sus/9th に置き換える確率</summary>
        public float unstableChordChance = 0.75f;
        /// <summary>この確信度以上なら sus を外し、最後を V に向かわせて明快にする</summary>
        public float clarityThreshold = 0.7f;
        /// <summary>確信度0のときの発音タイミングのゆらぎ(ミリ秒)</summary>
        public float maxHumanizeMs = 18f;
    }

    /// <summary>
    /// 推定した感情とシードから SongPlan(曲の設計図)を作る。UnityEngine非依存。
    /// ・Valence  → スケール(リディアン/長調/ドリアン/短調/フリジアン)、進行、メロディの形
    /// ・Arousal  → テンポ、リズムの細かさ、音数、強さ
    /// ・Dominance→ 低音の厚み、音域、力強い/繊細な音色
    /// ・確信度   → 低いと sus/9th とタイミングのゆらぎ、高いと明快な進行
    /// 同じ入力(感情・シード)なら必ず同じ SongPlan になる。
    /// </summary>
    public sealed class MusicComposer
    {
        /// <summary>合う進行の指定から外れたメロディの不利さ(範囲の距離に足す)。大きいほど選ばれにくい</summary>
        private const float IncompatiblePenalty = 10f;
        private static readonly string[] NoteNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
        private readonly DeterministicRandom _rng = new DeterministicRandom(1);
        private readonly List<int> _candidates = new List<int>(32);

        /// <param name="keySeed">キー選び用(最初の回答から決まり、途中で調が飛び回らないようにする)</param>
        /// <param name="seed">和音の味付けなど用(全回答から決まる)</param>
        /// <param name="keyRootOverride">0以上なら、この主音(MIDI番号)を使う(会話の読み方で決めたキー)</param>
        public SongPlan Compose(EmotionState s, ulong keySeed, ulong seed, ComposerSettings cfg, MaterialSet materials, int keyRootOverride = -1)
        {
            cfg ??= new ComposerSettings();
            float v = s.Valence, a = s.Arousal, d = s.Dominance, c = s.Confidence;
            float a01 = (a + 1f) * 0.5f;
            float d01 = (d + 1f) * 0.5f;

            var plan = new SongPlan { seed = seed };

            // ---- キーとスケール ----
            _rng.Reseed(keySeed);
            plan.rootMidi = cfg.keyRoots != null && cfg.keyRoots.Length > 0 ? cfg.keyRoots[_rng.Range(0, cfg.keyRoots.Length)] : 60;
            if (keyRootOverride >= 0) plan.rootMidi = keyRootOverride; // 乱数の進み方は変えない(素材選びが同じになるように)
            plan.mode = ModeFor(v, cfg);

            // ---- テンポ・強さ・跳ね ----
            plan.bpm = Math.Round(Lerp(cfg.minBpm, cfg.maxBpm, a01));
            plan.outputGain = (float)Math.Pow(10.0, -cfg.arousalLoudnessCompDb * a / 20.0);
            plan.velocityScale = Clamp(Lerp(cfg.minVelocity, cfg.maxVelocity, a01) * Lerp(0.9f, 1.05f, d01), 0.1f, 1f);
            plan.swing = cfg.maxSwing * Clamp(-a, 0f, 1f);
            plan.humanizeMs = (1f - Clamp(c, 0f, 1f)) * cfg.maxHumanizeMs;

            // ---- 素材を選ぶ ----
            // 素材選びはキー用シード(最初の回答)で行う。感情が同じ範囲にある間は同じ素材が選ばれ、
            // 回答のたびに進行やリズムがころころ変わらない。感情が動いて合う素材が変われば切り替わる。
            _rng.Reseed(keySeed ^ 0xA5A5A5A5UL);
            var prog = Pick(materials?.progressions, p => p.valence.Distance(v));
            var rhythm = Pick(materials?.rhythms, r => r.arousal.Distance(a));
            // メロディは、選んだ進行に合うもの(合う進行の指定があるもの)を優先する
            string progName = prog?.name ?? "";
            var motif = Pick(materials?.motifs, m => m.valence.Distance(v) + m.arousal.Distance(a)
                                                    + (m.IsCompatibleWith(progName) ? 0f : IncompatiblePenalty));
            var bassLine = Pick(materials?.basses, b => b.arousal.Distance(a));

            // 和音の味付け(確信度)は全回答のシードで決める
            _rng.Reseed(seed);

            if (prog != null && prog.useOwnScale) plan.mode = prog.scale; // 書いたスケールで鳴らす進行
            if (prog != null && prog.degrees != null && prog.degrees.Length > 0)
            {
                plan.progression = (int[])prog.degrees.Clone();
                plan.flavors = new ChordFlavor[plan.progression.Length];
                for (int i = 0; i < plan.flavors.Length; i++)
                    plan.flavors[i] = prog.flavors != null && i < prog.flavors.Length ? prog.flavors[i] : ChordFlavor.Triad;
            }
            // 書いたとおりの和音で鳴らす進行:和音はそのまま使い、確信度による味付けはしない
            if (prog != null && prog.asWritten && prog.chords != null && prog.chords.Length >= plan.progression.Length * 2)
            {
                plan.writtenChords = (WrittenChord[])prog.chords.Clone();
                plan.writtenShift = WrittenShift(plan.writtenChords);
            }
            else
            {
                ApplyConfidence(plan, c, cfg);
            }

            if (rhythm != null)
            {
                plan.kick = rhythm.kick;
                plan.snare = rhythm.snare;
                plan.hat = rhythm.hat;
                plan.bass = rhythm.bass;
                plan.arpRate = Math.Max(1, rhythm.arpRate);
            }
            plan.melody = motif != null && motif.notes != null ? (MotifNote[])motif.notes.Clone() : Array.Empty<MotifNote>();
            plan.melodyPitchMode = motif?.pitchMode ?? MelodyPitchMode.ChordRelative;
            plan.melodyBars = motif?.lengthBars ?? 0;
            if (bassLine != null && bassLine.notes != null && bassLine.notes.Length > 0)
            {
                plan.bassNotes = (MotifNote[])bassLine.notes.Clone();
                plan.bassBars = Math.Max(1, bassLine.lengthBars);
            }

            ApplyDominance(plan, v, a, d, cfg);

            plan.progressionName = prog?.name ?? "";
            plan.melodyName = motif?.name ?? "";
            plan.rhythmName = rhythm?.name ?? "";
            plan.bassName = bassLine?.name ?? "";

            plan.description =
                $"{NoteNames[((plan.rootMidi % 12) + 12) % 12]} {plan.mode} {plan.bpm:0}BPM / 進行:{prog?.name}{(plan.writtenChords != null ? "(書いたまま)" : "")} / リズム:{rhythm?.name} / " +
                $"メロディ:{motif?.name}({plan.melodyPatch}) / ベース:{bassLine?.name ?? rhythm?.name} / 確信度{c:0.00} ゆらぎ{plan.humanizeMs:0}ms";
            return plan;
        }

        /// <summary>
        /// 書いた和音を鳴らすときの音域のずらし(12の倍数)。
        /// 和音の上の音(ベースを除く)の平均が、主音の少し上(+8半音あたり)に来るようにする
        /// </summary>
        public static int WrittenShift(WrittenChord[] chords)
        {
            double sum = 0;
            int count = 0;
            foreach (var wc in chords)
            {
                if (wc?.notes == null) continue;
                int from = Arranger.UpperStart(wc);
                for (int i = from; i < wc.notes.Length; i++)
                {
                    sum += wc.notes[i];
                    count++;
                }
            }
            if (count == 0) return 0;
            double avg = sum / count;
            return (int)Math.Round((8.0 - avg) / 12.0) * 12;
        }

        public static ScaleMode ModeFor(float v, ComposerSettings cfg)
        {
            if (v >= cfg.lydianAbove) return ScaleMode.Lydian;
            if (v >= cfg.ionianAbove) return ScaleMode.Ionian;
            if (v >= cfg.dorianAbove) return ScaleMode.Dorian;
            if (v >= cfg.aeolianAbove) return ScaleMode.Aeolian;
            return ScaleMode.Phrygian;
        }

        /// <summary>確信度:低いほど sus/9th(不安定な響き)を混ぜ、高いと sus を外して最後を V に向ける</summary>
        private void ApplyConfidence(SongPlan plan, float c, ComposerSettings cfg)
        {
            double unstable = (1.0 - Clamp(c, 0f, 1f)) * cfg.unstableChordChance;
            for (int i = 0; i < plan.flavors.Length; i++)
            {
                if (_rng.NextDouble() < unstable)
                {
                    int k = _rng.Range(0, 3);
                    plan.flavors[i] = k == 0 ? ChordFlavor.Sus2 : k == 1 ? ChordFlavor.Sus4 : (plan.flavors[i] | ChordFlavor.Ninth);
                }
                else if (c >= cfg.clarityThreshold)
                {
                    plan.flavors[i] &= ~(ChordFlavor.Sus2 | ChordFlavor.Sus4);
                }
            }

            // 明快:長調系なら最後の小節を V7 にして頭の I に解決させる
            bool majorish = plan.mode == ScaleMode.Ionian || plan.mode == ScaleMode.Lydian;
            int last = plan.progression.Length - 1;
            if (c >= cfg.clarityThreshold && majorish && last >= 1 && plan.progression[0] == 0)
            {
                plan.progression[last] = 4;
                plan.flavors[last] = ChordFlavor.Seventh;
            }
        }

        /// <summary>Dominance:高いと低音を厚く広い音域・力強い音色、低いと低音を薄く繊細な音色</summary>
        private static void ApplyDominance(SongPlan plan, float v, float a, float d, ComposerSettings cfg)
        {
            if (d >= cfg.dominanceThreshold)
            {
                plan.bassOctave = -2;
                plan.padOctave = 0;
                plan.melodyOctave = 1;
                plan.bassVelocity = 0.95f;
                plan.melodyPatch = InstrumentId.Lead;
                plan.arpPatch = InstrumentId.Pluck;
                plan.counterPatch = InstrumentId.Strings;
                plan.highPadPatch = InstrumentId.Strings;
            }
            else if (d <= -cfg.dominanceThreshold)
            {
                plan.bassOctave = -1; // 低音を薄く
                plan.padOctave = 0;
                plan.melodyOctave = 1;
                plan.bassVelocity = 0.5f;
                plan.melodyPatch = v >= 0f ? InstrumentId.Bell : InstrumentId.Piano;
                plan.arpPatch = InstrumentId.Bell;
                plan.counterPatch = InstrumentId.Bell;
                plan.highPadPatch = InstrumentId.Pad;
            }
            else
            {
                plan.bassOctave = -2;
                plan.padOctave = 0;
                plan.melodyOctave = 1;
                plan.bassVelocity = 0.75f;
                plan.melodyPatch = a < 0f ? InstrumentId.Piano : InstrumentId.Lead;
                plan.arpPatch = InstrumentId.Pluck;
                plan.counterPatch = InstrumentId.Bell;
                plan.highPadPatch = InstrumentId.Strings;
            }
        }

        /// <summary>範囲に合う素材の中から乱数で選ぶ。合うものがなければ一番近いものから選ぶ。</summary>
        private T Pick<T>(List<T> list, Func<T, float> distance) where T : class
        {
            if (list == null || list.Count == 0) return null;
            float best = float.MaxValue;
            _candidates.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                float dist = distance(list[i]);
                if (dist < best - 1e-6f)
                {
                    best = dist;
                    _candidates.Clear();
                    _candidates.Add(i);
                }
                else if (Math.Abs(dist - best) <= 1e-6f)
                {
                    _candidates.Add(i);
                }
            }
            if (_candidates.Count == 0) return null;
            return list[_candidates[_rng.Range(0, _candidates.Count)]];
        }

        private static float Lerp(float x, float y, float t) => x + (y - x) * Clamp(t, 0f, 1f);
        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
