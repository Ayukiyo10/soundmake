using System;
using System.Collections.Generic;
using EmotionComposer.Music.Composition;

namespace EmotionComposer.Music.Midi
{
    /// <summary>MIDIを読み込むときの素材の種類</summary>
    public enum MidiMaterialKind
    {
        Progression = 0,
        Melody = 1,
        Drums = 2,
        Bass = 3,
    }

    /// <summary>
    /// 解析した MIDI を作曲用の素材に変換する(UnityEngine非依存)。
    /// 共通:4/4拍子、16分音符単位に丸める。1小節 = 16ステップ。
    /// ・コード進行:1小節に1和音。最低音を根音とし、指定したキー・スケール上の度数にする
    /// ・メロディ  :書いたとおり(主音からの半音数)。キーだけ移調して鳴らす
    /// ・ドラム    :DrumMap のノート番号でキック/スネア/ハイハットに振り分ける
    /// ・ベース    :各小節の最初の音をその小節の根音とみなし、そこからの半音数にする(どの進行にも合う)
    /// </summary>
    public static class MidiMaterialConverter
    {
        public static readonly string[] NoteNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };

        /// <summary>ファイル名から種類を推測する(prog/chord, mel, drum/rhythm, bass)</summary>
        public static MidiMaterialKind GuessKind(string fileName)
        {
            string n = (fileName ?? "").ToLowerInvariant();
            if (n.Contains("drum") || n.Contains("rhythm") || n.Contains("beat")) return MidiMaterialKind.Drums;
            if (n.Contains("bass")) return MidiMaterialKind.Bass;
            if (n.Contains("prog") || n.Contains("chord")) return MidiMaterialKind.Progression;
            return MidiMaterialKind.Melody;
        }

        public static int ToStep(long tick, MidiSong song) => (int)Math.Round(tick / song.TicksPerStep);

        /// <summary>曲の小節数(最後の音が含まれる小節まで)</summary>
        public static int BarCount(MidiSong song)
        {
            int lastStep = 0;
            foreach (var n in song.notes)
            {
                int s = ToStep(n.startTick, song);
                int e = Math.Max(s + 1, ToStep(n.endTick, song));
                lastStep = Math.Max(lastStep, Math.Max(s + 1, e));
            }
            return Math.Max(1, (lastStep + SongPlan.StepsPerBar - 1) / SongPlan.StepsPerBar);
        }

        private static void CheckCommon(MidiSong song, List<string> log)
        {
            if (song.notes.Count == 0) log.Add("音が1つも見つかりませんでした。");
            if (song.timeSigNumerator != 4 || song.timeSigDenominator != 4)
                log.Add($"拍子が {song.timeSigNumerator}/{song.timeSigDenominator} です。4/4 として読み込みます。");
        }

        private static float Velocity01(int v) => Math.Max(0.05f, Math.Min(1f, v / 127f));

        // ------------------------------------------------------------------
        // コード進行
        // ------------------------------------------------------------------

        public static ProgressionMaterial ToProgression(MidiSong song, int tonicPc, ScaleMode scale, string name, List<string> log)
        {
            CheckCommon(song, log);
            int bars = BarCount(song);
            var degrees = new int[bars];
            var flavors = new ChordFlavor[bars];
            int prevDegree = 0;
            var flavorPrev = ChordFlavor.Triad;
            var chordNotes = new List<int>();

            for (int b = 0; b < bars; b++)
            {
                int barStart = b * SongPlan.StepsPerBar;
                int barEnd = barStart + SongPlan.StepsPerBar;

                // その小節で最初に鳴り始める和音(同時に鳴り始める音の集まり)を使う
                int firstStep = int.MaxValue;
                int onsets = 0;
                int lastOnset = -1;
                foreach (var n in song.notes)
                {
                    int s = ToStep(n.startTick, song);
                    if (s < barStart || s >= barEnd) continue;
                    firstStep = Math.Min(firstStep, s);
                    if (s != lastOnset) { onsets++; lastOnset = s; }
                }

                chordNotes.Clear();
                if (firstStep == int.MaxValue)
                {
                    // 新しい和音がなければ、前の小節から鳴り続けている音を探し、なければ前の和音を続ける
                    foreach (var n in song.notes)
                        if (ToStep(n.startTick, song) < barStart && ToStep(n.endTick, song) > barStart) chordNotes.Add(n.pitch);
                    if (chordNotes.Count == 0)
                    {
                        degrees[b] = prevDegree;
                        flavors[b] = flavorPrev;
                        continue;
                    }
                }
                else
                {
                    foreach (var n in song.notes)
                        if (ToStep(n.startTick, song) == firstStep) chordNotes.Add(n.pitch);
                    if (onsets > 1) log.Add($"{b + 1}小節目に和音が複数あります。1小節に1和音として、最初の和音を使います。");
                }

                chordNotes.Sort();
                int root = chordNotes[0];
                int rel = Mod12(root - tonicPc);
                int degree = SemitoneToDegree(scale, rel, out bool exact);
                if (!exact)
                    log.Add($"{b + 1}小節目の和音の根音({NoteNames[Mod12(root)]})はスケールの外の音です。近い度数({degree + 1})として扱います。");

                var pcs = new HashSet<int>();
                foreach (var p in chordNotes) pcs.Add(Mod12(p - root));
                bool third = pcs.Contains(3) || pcs.Contains(4);
                var flavor = ChordFlavor.Triad;
                if (!third)
                {
                    if (pcs.Contains(2)) flavor |= ChordFlavor.Sus2;
                    else if (pcs.Contains(5)) flavor |= ChordFlavor.Sus4;
                }
                if (pcs.Contains(10) || pcs.Contains(11)) flavor |= ChordFlavor.Seventh;
                if (third && pcs.Contains(2)) flavor |= ChordFlavor.Ninth;

                degrees[b] = degree;
                flavors[b] = flavor;
                prevDegree = degree;
                flavorPrev = flavor;
            }

            // 書いたスケールのまま鳴らす(Valence でスケールを変えると和音の響きが変わって濁るため)
            return new ProgressionMaterial { name = name, degrees = degrees, flavors = flavors, useOwnScale = true, scale = scale };
        }

        // ------------------------------------------------------------------
        // コード進行(書いたとおりの和音・半小節単位)
        // ------------------------------------------------------------------

        private struct StepNote
        {
            public int start, end, pitch;
        }

        /// <summary>
        /// 書いた和音をそのまま鳴らす進行に変換する。和音は半小節ごとに持つ。
        /// ・各小節(または半小節)で鳴り始める音をまとめて1つの和音にする(刻み・分散和音もまとめられる)
        /// ・16分音符より短い音は装飾音として無視する
        /// ・小節の最後の8分音符で鳴り始め、次の小節の頭にも出てくる(または次の小節へ伸びる)音は、先取りとして次の小節の和音に入れる
        /// ・3拍目から次の和音に変わるのは、3拍目の頭で
        ///   (a) 2音以上が同時に鳴り始め、前半にない音を含むとき(ブロックで書いた和音の変化)
        ///   (b) 後半で一番低い音が3拍目の頭で鳴り、前半の最低音と音名が違い、前半の最低音から5度以内のとき(ベースの動き)
        /// ・新しい音がない半小節は、前から鳴り続けている音、なければ前の和音を続ける
        /// </summary>
        public static ProgressionMaterial ToProgressionAsWritten(MidiSong song, int tonicPc, ScaleMode scale, string name, List<string> log)
        {
            CheckCommon(song, log);
            int bars = BarCount(song);
            int refMidi = 60 + Mod12(tonicPc);
            const int Spb = SongPlan.StepsPerBar;
            const int Half = Spb / 2;

            // 16分音符の位置に直す。短すぎる音(装飾音)は除く
            var notes = new List<StepNote>();
            int graces = 0;
            foreach (var n in song.notes)
            {
                int st = ToStep(n.startTick, song);
                int en = ToStep(n.endTick, song);
                if (en - st < 1) { graces++; continue; }
                notes.Add(new StepNote { start = st, end = en, pitch = n.pitch });
            }
            if (graces > 0) log.Add($"16分音符より短い音(装飾音)を {graces} 個、和音に含めずに読みました。");

            // 先取り(小節の最後の8分音符で鳴り始め、次の小節に属する和音)を探す。
            // 同時に鳴り始める音のまとまりごとに判定し、
            //  ・次の小節へ伸びている、または
            //  ・今の小節の和音にない音を含み、半分以上の音が次の小節の1拍目にも出てくる
            // ときに先取りとみなす(今の和音の刻みを繰り返しているだけの音は先取りにしない)
            var moved = new bool[notes.Count];
            int anticipations = 0;
            var groups = new SortedDictionary<int, List<int>>();
            for (int i = 0; i < notes.Count; i++)
            {
                if (notes[i].start % Spb < Spb - 2) continue;
                if (!groups.TryGetValue(notes[i].start, out var g)) groups[notes[i].start] = g = new List<int>();
                g.Add(i);
            }
            foreach (var kv in groups)
            {
                int st = kv.Key;
                int bar = st / Spb;
                int barStart0 = bar * Spb;
                int nextStart = ((bar + 1) % bars) * Spb;
                var cur = new HashSet<int>();
                var next = new HashSet<int>();
                foreach (var m in notes)
                {
                    if (m.start >= barStart0 && m.start < st) cur.Add(Mod12(m.pitch));
                    if (m.start >= nextStart && m.start < nextStart + 4) next.Add(Mod12(m.pitch));
                }
                var grp = new HashSet<int>();
                bool crosses = false;
                foreach (int i in kv.Value)
                {
                    grp.Add(Mod12(notes[i].pitch));
                    if (notes[i].end > (bar + 1) * Spb) crosses = true;
                }
                int shared = 0;
                foreach (int pc in grp) if (next.Contains(pc)) shared++;
                if (crosses || (!cur.IsSupersetOf(grp) && shared * 2 >= grp.Count))
                {
                    foreach (int i in kv.Value) moved[i] = true;
                    anticipations += kv.Value.Count;
                }
            }
            if (anticipations > 0) log.Add($"小節の終わりで先取りしている音を {anticipations} 個、次の小節の和音として扱いました。");

            var chords = new WrittenChord[bars * 2];
            var degrees = new int[bars];
            var flavors = new ChordFlavor[bars];
            WrittenChord prev = null;
            var tmp = new List<int>();

            for (int b = 0; b < bars; b++)
            {
                int barStart = b * Spb;
                var first = Collect(notes, moved, barStart, barStart + Half);
                var second = Collect(notes, moved, barStart + Half, barStart + Spb);

                // 新しい音がない前半:鳴り続けている音、なければ前の和音
                List<int> firstSet = first.Count > 0 ? first : Held(notes, barStart);
                if (firstSet.Count == 0 && prev != null)
                {
                    firstSet = new List<int>(prev.notes.Length);
                    foreach (int semi in prev.notes) firstSet.Add(refMidi + semi);
                }

                bool split = second.Count > 0 && ShouldSplit(notes, moved, barStart, first.Count > 0 ? first : firstSet, second);
                WrittenChord c1, c2;
                if (split)
                {
                    c1 = first.Count > 0 ? Make(first, refMidi, scale, tonicPc) : (firstSet.Count > 0 ? Make(firstSet, refMidi, scale, tonicPc) : prev);
                    c2 = Make(second, refMidi, scale, tonicPc);
                    log.Add($"{b + 1}小節目:3拍目で和音が変わる({c1?.label} → {c2.label})として読みました。");
                }
                else
                {
                    tmp.Clear();
                    tmp.AddRange(first);
                    tmp.AddRange(second);
                    if (first.Count == 0)
                    {
                        // 小節の頭に新しい音がない:鳴り続けている音(または前の和音)のまま
                        c1 = firstSet.Count > 0 ? Make(firstSet, refMidi, scale, tonicPc) : prev;
                        if (c1 == null && tmp.Count > 0) c1 = Make(tmp, refMidi, scale, tonicPc);
                    }
                    else
                    {
                        c1 = Make(tmp, refMidi, scale, tonicPc);
                    }
                    c2 = c1;
                }
                if (c1 == null)
                {
                    // 曲の頭に音がない:主和音にしておく
                    c1 = c2 = new WrittenChord { notes = new[] { 0, 4, 7 }, degree = 0, label = "?" };
                    log.Add($"{b + 1}小節目に和音が見つかりません。主和音として扱います。");
                }
                chords[b * 2] = c1;
                chords[b * 2 + 1] = c2;
                degrees[b] = c1.degree;
                flavors[b] = ChordFlavor.Triad;
                prev = c2;
            }

            // 1小節目の頭に音がなかったときは、最後の和音から続いているとみなす
            if (chords.Length > 0 && chords[0].label == "?" && prev != null && prev.label != "?")
            {
                chords[0] = chords[1] = prev;
                degrees[0] = prev.degree;
            }

            return new ProgressionMaterial
            {
                name = name,
                degrees = degrees,
                flavors = flavors,
                useOwnScale = true,
                scale = scale,
                asWritten = true,
                chords = chords,
            };
        }

        /// <summary>from〜to で鳴り始める音の高さ(重複なし・低い順)</summary>
        private static List<int> Collect(List<StepNote> notes, bool[] moved, int from, int to)
        {
            var set = new SortedSet<int>();
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                int s = n.start;
                if (moved[i]) s = (s / SongPlan.StepsPerBar + 1) * SongPlan.StepsPerBar; // 先取り:次の小節の頭として扱う
                if (s >= from && s < to) set.Add(n.pitch);
            }
            return new List<int>(set);
        }

        /// <summary>step の時点で前から鳴り続けている音</summary>
        private static List<int> Held(List<StepNote> notes, int step)
        {
            var set = new SortedSet<int>();
            foreach (var n in notes) if (n.start < step && n.end > step) set.Add(n.pitch);
            return new List<int>(set);
        }

        private static bool ShouldSplit(List<StepNote> notes, bool[] moved, int barStart, List<int> first, List<int> second)
        {
            int at = barStart + SongPlan.StepsPerBar / 2;
            var onset = new List<int>();
            for (int i = 0; i < notes.Count; i++)
                if (!moved[i] && notes[i].start == at) onset.Add(notes[i].pitch);
            if (onset.Count == 0) return false;

            var firstPcs = new HashSet<int>();
            foreach (int p in first) firstPcs.Add(Mod12(p));
            var onsetPcs = new HashSet<int>();
            foreach (int p in onset) onsetPcs.Add(Mod12(p));

            // (a) ブロックで書いた和音の変化
            if (onset.Count >= 2 && !firstPcs.IsSupersetOf(onsetPcs)) return true;

            // (b) ベースの動き
            int lowOnset = int.MaxValue;
            foreach (int p in onset) lowOnset = Math.Min(lowOnset, p);
            int lowSecond = second.Count > 0 ? second[0] : int.MaxValue;
            if (first.Count == 0) return lowOnset == lowSecond;
            int lowFirst = first[0];
            return lowOnset == lowSecond && Mod12(lowOnset) != Mod12(lowFirst) && lowOnset <= lowFirst + 7;
        }

        private static WrittenChord Make(List<int> pitches, int refMidi, ScaleMode scale, int tonicPc)
        {
            var sorted = new List<int>(pitches);
            sorted.Sort();
            // 同じ高さの重複を除き、多すぎるときは低い方から10音まで
            var uniq = new List<int>();
            foreach (int p in sorted) if (uniq.Count == 0 || uniq[uniq.Count - 1] != p) uniq.Add(p);
            if (uniq.Count > 10) uniq.RemoveRange(10, uniq.Count - 10);
            var semis = new int[uniq.Count];
            for (int i = 0; i < uniq.Count; i++) semis[i] = uniq[i] - refMidi;
            int degree = SemitoneToDegree(scale, Mod12(semis[0]), out _);
            return new WrittenChord
            {
                notes = semis,
                degree = degree,
                label = ChordNamer.Name(semis, Mod12(tonicPc), ChordNamer.PrefersSharps(tonicPc)),
            };
        }

        /// <summary>主音からの半音数 → スケール度数(0〜6)。スケール外なら一番近い度数(同じ距離なら下)</summary>
        public static int SemitoneToDegree(ScaleMode scale, int rel, out bool exact)
        {
            int best = 0, bestDist = int.MaxValue;
            for (int d = 0; d < 7; d++)
            {
                int st = MusicTheory.DegreeToSemitones(scale, d);
                if (st == rel) { exact = true; return d; }
                int dist = Math.Min(Mod12(rel - st), Mod12(st - rel));
                // 下の音を優先(rel が st より半音上なら st を選ぶ)
                bool below = Mod12(rel - st) <= Mod12(st - rel);
                if (dist < bestDist || (dist == bestDist && below)) { bestDist = dist; best = d; }
            }
            exact = false;
            return best;
        }

        // ------------------------------------------------------------------
        // メロディ(書いたとおり)
        // ------------------------------------------------------------------

        /// <param name="tonicPc">メロディのキーの主音(0=C … 11=B)</param>
        public static MotifMaterial ToMelody(MidiSong song, int tonicPc, string name, List<string> log)
        {
            CheckCommon(song, log);
            int tonicRef = 60 + Mod12(tonicPc); // 主音の基準(C4〜B4)
            var notes = new List<MotifNote>();
            foreach (var n in song.notes)
            {
                int s = ToStep(n.startTick, song);
                int len = Math.Max(1, ToStep(n.endTick, song) - s);
                notes.Add(MotifNote.FromSemitone(s / SongPlan.StepsPerBar, s % SongPlan.StepsPerBar, n.pitch - tonicRef, len, Velocity01(n.velocity)));
            }
            return new MotifMaterial
            {
                name = name,
                pitchMode = MelodyPitchMode.AsWritten,
                notes = notes.ToArray(),
                lengthBars = BarCount(song),
            };
        }

        // ------------------------------------------------------------------
        // ドラム(独自の配置)
        // ------------------------------------------------------------------

        public static RhythmMaterial ToRhythm(MidiSong song, DrumMap map, string name, List<string> log)
        {
            CheckCommon(song, log);
            map ??= new DrumMap();
            int bars = BarCount(song);
            int total = bars * SongPlan.StepsPerBar;
            var kick = NewPattern(total);
            var snare = NewPattern(total);
            var hat = NewPattern(total);
            var unknown = new SortedSet<int>();

            foreach (var n in song.notes)
            {
                int s = ToStep(n.startTick, song);
                if (s < 0 || s >= total) continue;
                char ch = n.velocity >= 100 ? 'x' : n.velocity >= 60 ? 'o' : 'g';
                if (DrumMap.Contains(map.kick, n.pitch)) Put(kick, s, ch);
                else if (DrumMap.Contains(map.snare, n.pitch)) Put(snare, s, ch);
                else if (DrumMap.Contains(map.hat, n.pitch)) Put(hat, s, ch);
                else unknown.Add(n.pitch);
            }
            if (unknown.Count > 0)
                log.Add($"ドラムの配置に無いノート番号があり、無視しました: {string.Join(", ", unknown)}");

            return new RhythmMaterial
            {
                name = name,
                kick = new string(kick),
                snare = new string(snare),
                hat = new string(hat),
                bass = "x.......x.......",
                arpRate = 2,
            };
        }

        private static char[] NewPattern(int len)
        {
            var a = new char[len];
            for (int i = 0; i < len; i++) a[i] = '.';
            return a;
        }

        /// <summary>同じ位置に重なったら強い方を残す</summary>
        private static void Put(char[] p, int i, char ch)
        {
            if (Strength(ch) > Strength(p[i])) p[i] = ch;
        }

        private static int Strength(char c) => c == 'x' ? 3 : c == 'o' ? 2 : c == 'g' ? 1 : 0;

        // ------------------------------------------------------------------
        // ベース(小節の最初の音=根音)
        // ------------------------------------------------------------------

        public static BassMaterial ToBass(MidiSong song, string name, List<string> log)
        {
            CheckCommon(song, log);
            int bars = BarCount(song);
            var rootOfBar = new int[bars];
            for (int b = 0; b < bars; b++) rootOfBar[b] = int.MinValue;

            // 各小節で最初に鳴る音(同時なら低い方)を、その小節の根音とする
            foreach (var n in song.notes)
            {
                int s = ToStep(n.startTick, song);
                int b = s / SongPlan.StepsPerBar;
                if (b < 0 || b >= bars) continue;
                if (rootOfBar[b] == int.MinValue) rootOfBar[b] = n.pitch; // notes は開始順・低い順に並んでいる
            }

            var notes = new List<MotifNote>();
            foreach (var n in song.notes)
            {
                int s = ToStep(n.startTick, song);
                int b = s / SongPlan.StepsPerBar;
                if (b < 0 || b >= bars) continue;
                int len = Math.Max(1, ToStep(n.endTick, song) - s);
                notes.Add(MotifNote.FromSemitone(b, s % SongPlan.StepsPerBar, n.pitch - rootOfBar[b], len, Velocity01(n.velocity)));
            }
            int emptyBars = 0;
            for (int b = 0; b < bars; b++) if (rootOfBar[b] == int.MinValue) emptyBars++;
            if (emptyBars > 0) log.Add($"音の無い小節が{emptyBars}個あります(その小節はベースが休みになります)。");

            return new BassMaterial { name = name, notes = notes.ToArray(), lengthBars = bars };
        }

        private static int Mod12(int v) => ((v % 12) + 12) % 12;
    }
}
