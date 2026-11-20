using System.Collections.Generic;

namespace EmotionComposer.Music.Composition
{
    /// <summary>
    /// 初期の素材集。アセット作成時に一度だけ書き込み、その後は Inspector で追加・編集する。
    /// 度数は「今のスケール上の度数」なので、同じ進行でも長調/短調/リディアン等で響きが変わる。
    /// </summary>
    public static class DefaultMaterials
    {
        private const ChordFlavor T = ChordFlavor.Triad;
        private const ChordFlavor S7 = ChordFlavor.Seventh;
        private const ChordFlavor S9 = ChordFlavor.Seventh | ChordFlavor.Ninth;
        private const ChordFlavor Add9 = ChordFlavor.Ninth;
        private const ChordFlavor Sus2 = ChordFlavor.Sus2;
        private const ChordFlavor Sus4 = ChordFlavor.Sus4;

        public static MaterialSet Create()
        {
            var set = new MaterialSet();

            // ---------------- コード進行 ----------------
            set.progressions.AddRange(new List<ProgressionMaterial>
            {
                P("明るいポップ (I–V–vi–IV)", new[] { 0, 4, 5, 3 }, new[] { T, T, S7, Add9 }, 0.0f, 1f),
                P("王道 (IV–V–iii–vi)", new[] { 3, 4, 2, 5 }, new[] { S7, T, S7, T }, 0.1f, 1f),
                P("カノン風 (I–V–vi–iii)", new[] { 0, 4, 5, 2 }, new[] { T, T, T, S7 }, 0.2f, 1f),
                P("穏やか (I–vi–IV–V)", new[] { 0, 5, 3, 4 }, new[] { S7, S7, S9, Sus4 }, 0.0f, 1f),
                P("浮遊 (Imaj7–IVmaj9)", new[] { 0, 3, 0, 3 }, new[] { S7, S9, Add9, S9 }, -0.25f, 0.8f),
                P("ミクソ (I–bVII–IV–I)", new[] { 0, 6, 3, 0 }, new[] { T, T, Add9, T }, 0.0f, 0.8f),
                P("ドリアンの揺れ (i–IV)", new[] { 0, 3, 0, 3 }, new[] { S7, T, S7, Sus2 }, -0.45f, 0.3f),
                P("切ない短調 (i–VI–III–VII)", new[] { 0, 5, 2, 6 }, new[] { T, S7, T, T }, -1f, 0.1f),
                P("下降 (i–VII–VI–V)", new[] { 0, 6, 5, 4 }, new[] { T, T, S7, T }, -1f, 0f),
                P("暗い反復 (i–iv–i–v)", new[] { 0, 3, 0, 4 }, new[] { T, S7, T, T }, -1f, 0.05f),
                P("フリジアン (i–bII–i–bVII)", new[] { 0, 1, 0, 6 }, new[] { T, T, Sus4, T }, -1f, -0.3f),
            });

            // ---------------- リズム ----------------
            set.rhythms.AddRange(new List<RhythmMaterial>
            {
                R("静か", "x...............", "................", "........g.......", "x...............", 4, -1f, -0.45f),
                R("ゆったり", "x.......x.......", "........x.......", "....g.......g...", "x.......x.......", 4, -0.75f, 0f),
                R("ミディアム", "x.......x.x.....", "....x.......x...", "..o...o...o...o.", "x.....x.x.....f.", 2, -0.3f, 0.4f),
                R("ハーフタイム", "x..x......x.....", "........x.......", "o.o.o.o.o.o.o.o.", "x..x......x.....", 2, -0.2f, 0.5f),
                R("ノリ", "x...x...x...x...", "....x.......x...", "o.o.o.o.o.o.o.o.", "x.x...x.x.o...f.", 2, 0.1f, 0.75f),
                R("疾走", "x...x...x...x.x.", "....x..g....x.g.", "ogogogogogogogog", "x.x.x.x.x.x.o.f.", 1, 0.5f, 1f),
            });

            // ---------------- メロディのモチーフ(度数は和音の根音から) ----------------
            set.motifs.AddRange(new List<MotifMaterial>
            {
                M("明るい・まばら", 0f, 1f, -1f, 0.2f, new[]
                {
                    N(0, 0, 4, 8), N(0, 8, 7, 8),
                    N(1, 0, 2, 8), N(1, 8, 4, 8),
                    N(2, 0, 4, 8), N(2, 8, 2, 8),
                    N(3, 0, 2, 12), N(3, 12, 4, 4, 0.6f),
                }),
                M("明るい・歌う", 0f, 1f, -0.3f, 0.6f, new[]
                {
                    N(0, 0, 4, 4), N(0, 4, 2, 2, 0.65f), N(0, 6, 4, 2, 0.7f), N(0, 8, 7, 6), N(0, 14, 6, 2, 0.6f),
                    N(1, 0, 2, 4), N(1, 4, 0, 4, 0.7f), N(1, 8, 4, 8),
                    N(2, 0, 0, 2), N(2, 2, 2, 2, 0.65f), N(2, 4, 4, 4), N(2, 8, 2, 4, 0.7f), N(2, 12, 1, 4, 0.6f),
                    N(3, 0, 2, 6), N(3, 6, 1, 2, 0.6f), N(3, 8, 0, 4, 0.7f), N(3, 12, 4, 4, 0.65f),
                }),
                M("明るい・はずむ", 0.1f, 1f, 0.3f, 1f, new[]
                {
                    N(0, 0, 0, 2), N(0, 2, 2, 2, 0.6f), N(0, 4, 4, 2), N(0, 6, 7, 2, 0.7f), N(0, 8, 4, 2), N(0, 10, 2, 2, 0.6f), N(0, 12, 4, 4),
                    N(1, 0, 2, 2), N(1, 2, 4, 2, 0.6f), N(1, 4, 7, 2), N(1, 6, 4, 2, 0.6f), N(1, 8, 2, 4), N(1, 12, 1, 4, 0.6f),
                    N(2, 0, 4, 2), N(2, 2, 2, 2, 0.6f), N(2, 4, 0, 2), N(2, 6, 2, 2, 0.6f), N(2, 8, 4, 6), N(2, 14, 5, 2, 0.6f),
                    N(3, 0, 4, 4), N(3, 4, 2, 2, 0.6f), N(3, 6, 1, 2, 0.6f), N(3, 8, 0, 8),
                }),
                M("ただよう", -0.4f, 0.6f, -1f, 0.3f, new[]
                {
                    N(0, 0, 1, 8, 0.6f), N(0, 8, 4, 8, 0.6f),
                    N(1, 0, 1, 8, 0.6f), N(1, 8, 2, 8, 0.6f),
                    N(2, 0, 4, 12, 0.6f), N(2, 12, 1, 4, 0.5f),
                    N(3, 0, 2, 16, 0.55f),
                }),
                M("沈む・まばら", -1f, 0f, -1f, 0.1f, new[]
                {
                    N(0, 0, 4, 8, 0.65f), N(0, 8, 2, 8, 0.6f),
                    N(1, 0, 2, 6, 0.6f), N(1, 6, 1, 2, 0.5f), N(1, 8, 0, 8, 0.6f),
                    N(2, 0, 4, 4, 0.65f), N(2, 4, 3, 4, 0.55f), N(2, 8, 2, 8, 0.6f),
                    N(3, 0, 1, 8, 0.6f), N(3, 8, 0, 8, 0.55f),
                }),
                M("切ない", -1f, 0.1f, -0.3f, 0.7f, new[]
                {
                    N(0, 0, 0, 3), N(0, 3, 2, 3, 0.65f), N(0, 6, 4, 2, 0.7f), N(0, 8, 3, 4), N(0, 12, 2, 4, 0.65f),
                    N(1, 0, 4, 4), N(1, 4, 2, 2, 0.6f), N(1, 6, 1, 2, 0.6f), N(1, 8, 0, 6), N(1, 14, -1, 2, 0.55f),
                    N(2, 0, 0, 2), N(2, 2, 2, 2, 0.6f), N(2, 4, 4, 4), N(2, 8, 5, 4, 0.7f), N(2, 12, 4, 4, 0.65f),
                    N(3, 0, 2, 4), N(3, 4, 1, 4, 0.6f), N(3, 8, 0, 8),
                }),
                M("張りつめる", -1f, 0f, 0.3f, 1f, new[]
                {
                    N(0, 0, 0, 1), N(0, 2, 0, 1, 0.6f), N(0, 3, 1, 1, 0.6f), N(0, 4, 2, 2), N(0, 6, 1, 2, 0.6f),
                    N(0, 8, 0, 1), N(0, 10, 0, 1, 0.6f), N(0, 11, -1, 1, 0.6f), N(0, 12, 0, 4),
                    N(1, 0, 2, 1), N(1, 2, 2, 1, 0.6f), N(1, 3, 3, 1, 0.6f), N(1, 4, 4, 2), N(1, 6, 3, 2, 0.6f),
                    N(1, 8, 2, 2), N(1, 10, 1, 2, 0.6f), N(1, 12, 0, 4),
                    N(2, 0, 0, 1), N(2, 2, 0, 1, 0.6f), N(2, 3, 1, 1, 0.6f), N(2, 4, 2, 2), N(2, 6, 1, 2, 0.6f),
                    N(2, 8, 0, 1), N(2, 10, 0, 1, 0.6f), N(2, 11, -1, 1, 0.6f), N(2, 12, 0, 4),
                    N(3, 0, 4, 2), N(3, 2, 3, 2, 0.65f), N(3, 4, 2, 2), N(3, 6, 1, 2, 0.65f), N(3, 8, 0, 8),
                }),
            });

            return set;
        }

        private static ProgressionMaterial P(string name, int[] degrees, ChordFlavor[] flavors, float vMin, float vMax) =>
            new ProgressionMaterial { name = name, degrees = degrees, flavors = flavors, valence = new FitRange(vMin, vMax) };

        private static RhythmMaterial R(string name, string kick, string snare, string hat, string bass, int arpRate, float aMin, float aMax) =>
            new RhythmMaterial { name = name, kick = kick, snare = snare, hat = hat, bass = bass, arpRate = arpRate, arousal = new FitRange(aMin, aMax) };

        private static MotifMaterial M(string name, float vMin, float vMax, float aMin, float aMax, MotifNote[] notes) =>
            new MotifMaterial { name = name, notes = notes, valence = new FitRange(vMin, vMax), arousal = new FitRange(aMin, aMax) };

        private static MotifNote N(int bar, int step, int degree, int length, float velocity = 0.8f) =>
            new MotifNote(bar, step, degree, length, velocity);
    }
}
