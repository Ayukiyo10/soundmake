using System;
using System.Collections.Generic;

namespace EmotionComposer.Music.Composition
{
    /// <summary>
    /// 鳴っている音から和音の名前を推測する(確認用の表示に使う。音の鳴らし方には影響しない)。
    /// 例: C E G B → "Cmaj7"、E♭ G C(ベース E♭) → "Cm/E♭"
    /// </summary>
    public static class ChordNamer
    {
        private static readonly string[] FlatNames = { "C", "D♭", "D", "E♭", "E", "F", "G♭", "G", "A♭", "A", "B♭", "B" };
        private static readonly string[] SharpNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        /// <summary>シャープで書くキー(主音が G, D, A, E, B, F#)。それ以外はフラットで書く</summary>
        public static bool PrefersSharps(int tonicPc)
        {
            int t = Mod12(tonicPc);
            return t == 7 || t == 2 || t == 9 || t == 4 || t == 11 || t == 6;
        }

        // (根音からの半音の集合, 表記) 。上ほど優先
        private static readonly (int[] pcs, string suffix)[] Templates =
        {
            (new[] { 0, 4, 7, 11, 2 }, "maj9"), (new[] { 0, 3, 7, 10, 2 }, "m9"), (new[] { 0, 4, 7, 10, 2 }, "9"),
            (new[] { 0, 4, 7, 11 }, "maj7"), (new[] { 0, 3, 7, 10 }, "m7"), (new[] { 0, 4, 7, 10 }, "7"),
            (new[] { 0, 3, 6, 10 }, "m7♭5"), (new[] { 0, 3, 6, 9 }, "dim7"), (new[] { 0, 3, 7, 11 }, "mM7"),
            (new[] { 0, 4, 7, 9 }, "6"), (new[] { 0, 3, 7, 9 }, "m6"), (new[] { 0, 4, 7, 2 }, "add9"), (new[] { 0, 3, 7, 2 }, "madd9"),
            (new[] { 0, 5, 7, 10 }, "7sus4"), (new[] { 0, 5, 7, 2 }, "sus4(9)"), (new[] { 0, 4, 10 }, "7"), (new[] { 0, 3, 10 }, "m7"), (new[] { 0, 4, 11 }, "maj7"),
            (new[] { 0, 4, 7 }, ""), (new[] { 0, 3, 7 }, "m"), (new[] { 0, 3, 6 }, "dim"), (new[] { 0, 4, 8 }, "aug"),
            (new[] { 0, 2, 7 }, "sus2"), (new[] { 0, 5, 7 }, "sus4"), (new[] { 0, 7 }, "5"),
        };

        /// <summary>
        /// 音(MIDI番号や半音数。低い順でなくてもよい)から名前を付ける。
        /// transpose は表示用に足す半音数(半音数で渡すときは主音の音名)。sharps で #/♭ の書き方を選ぶ
        /// </summary>
        public static string Name(IReadOnlyList<int> notes, int transpose = 0, bool sharps = false)
        {
            var names = sharps ? SharpNames : FlatNames;
            if (notes == null || notes.Count == 0) return "-";
            int bass = int.MaxValue;
            var pcs = new HashSet<int>();
            foreach (int n in notes)
            {
                bass = Math.Min(bass, n);
                pcs.Add(Mod12(n + transpose));
            }
            int bassPc = Mod12(bass + transpose);
            if (pcs.Count == 1) return names[bassPc];

            string best = null;
            int bestScore = int.MinValue;
            foreach (int root in pcs)
            {
                for (int t = 0; t < Templates.Length; t++)
                {
                    var tpl = Templates[t].pcs;
                    bool all = true;
                    foreach (int p in tpl) if (!pcs.Contains(Mod12(root + p))) { all = false; break; }
                    if (!all) continue;
                    int extra = pcs.Count - tpl.Length; // 名前に表れない音の数
                    // 多くの音を説明でき、余りが少なく、ベースが根音のものを優先
                    int score = tpl.Length * 10 - extra * 12 - t + (root == bassPc ? 8 : 0);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        string name = names[root] + Templates[t].suffix;
                        if (extra > 0) name += "(+" + extra + ")";
                        if (root != bassPc) name += "/" + names[bassPc];
                        best = name;
                    }
                }
            }
            if (best != null) return best;

            // どの形にも当てはまらない:音名を並べる
            var list = new List<int>(pcs);
            list.Sort();
            var parts = new List<string>();
            foreach (int p in list) parts.Add(names[p]);
            return "{" + string.Join(" ", parts) + "}";
        }

        private static int Mod12(int x) => ((x % 12) + 12) % 12;
    }
}
