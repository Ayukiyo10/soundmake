using System;

namespace EmotionComposer.Music.Composition
{
    /// <summary>スケール(旋法)</summary>
    public enum ScaleMode
    {
        /// <summary>長調(イオニアン)</summary>
        Ionian = 0,
        Dorian = 1,
        Phrygian = 2,
        Lydian = 3,
        Mixolydian = 4,
        /// <summary>短調(エオリアン)</summary>
        Aeolian = 5,
        HarmonicMinor = 6,
    }

    /// <summary>和音の響きの種類(組み合わせ可)</summary>
    [Flags]
    public enum ChordFlavor
    {
        /// <summary>普通の三和音</summary>
        Triad = 0,
        /// <summary>7th を足す</summary>
        Seventh = 1 << 0,
        /// <summary>9th を足す</summary>
        Ninth = 1 << 1,
        /// <summary>3rd の代わりに 2nd(浮遊感)</summary>
        Sus2 = 1 << 2,
        /// <summary>3rd の代わりに 4th(浮遊感)</summary>
        Sus4 = 1 << 3,
    }

    /// <summary>スケールと和音の計算</summary>
    public static class MusicTheory
    {
        private static readonly int[][] Intervals =
        {
            new[] { 0, 2, 4, 5, 7, 9, 11 }, // Ionian
            new[] { 0, 2, 3, 5, 7, 9, 10 }, // Dorian
            new[] { 0, 1, 3, 5, 7, 8, 10 }, // Phrygian
            new[] { 0, 2, 4, 6, 7, 9, 11 }, // Lydian
            new[] { 0, 2, 4, 5, 7, 9, 10 }, // Mixolydian
            new[] { 0, 2, 3, 5, 7, 8, 10 }, // Aeolian
            new[] { 0, 2, 3, 5, 7, 8, 11 }, // Harmonic minor
        };

        /// <summary>
        /// スケール度数(0=主音、負やオクターブ超えも可)を主音からの半音数に変換する。
        /// 例: Ionian で 7 → 12(1オクターブ上の主音)
        /// </summary>
        public static int DegreeToSemitones(ScaleMode mode, int degree)
        {
            var iv = Intervals[(int)mode];
            int octave = FloorDiv(degree, 7);
            int idx = degree - octave * 7;
            return octave * 12 + iv[idx];
        }

        /// <summary>主音のMIDI番号とスケール度数からMIDI番号を求める</summary>
        public static int DegreeToMidi(int rootMidi, ScaleMode mode, int degree) =>
            rootMidi + DegreeToSemitones(mode, degree);

        /// <summary>
        /// スケール上に3度ずつ積んだ和音を作る。chordDegree は和音の根音の度数(0=I, 4=V など)。
        /// 結果は notes に低い順で入り、個数を返す。
        /// </summary>
        public static int BuildChord(int rootMidi, ScaleMode mode, int chordDegree, ChordFlavor flavor, int[] notes)
        {
            int n = 0;
            notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree);
            if ((flavor & ChordFlavor.Sus2) != 0) notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree + 1);
            else if ((flavor & ChordFlavor.Sus4) != 0) notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree + 3);
            else notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree + 2);
            notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree + 4);
            if ((flavor & ChordFlavor.Seventh) != 0 && n < notes.Length) notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree + 6);
            if ((flavor & ChordFlavor.Ninth) != 0 && n < notes.Length) notes[n++] = DegreeToMidi(rootMidi, mode, chordDegree + 8);
            return n;
        }

        /// <summary>音を指定の音域(low以上 low+12未満)へオクターブ移動する</summary>
        public static int FitToRange(int midi, int low)
        {
            while (midi < low) midi += 12;
            while (midi >= low + 12) midi -= 12;
            return midi;
        }

        private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);
    }
}
