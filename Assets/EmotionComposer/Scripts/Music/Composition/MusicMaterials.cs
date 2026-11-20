using System;
using System.Collections.Generic;

namespace EmotionComposer.Music.Composition
{
    /// <summary>素材が合う V または A の範囲(-1〜+1)</summary>
    [Serializable]
    public struct FitRange
    {
        public float min;
        public float max;

        public FitRange(float min, float max) { this.min = min; this.max = max; }

        public bool Contains(float v) => v >= min && v <= max;

        /// <summary>範囲外のときの距離(範囲内なら0)</summary>
        public float Distance(float v) => v < min ? min - v : (v > max ? v - max : 0f);
    }

    /// <summary>メロディの音の高さの解釈</summary>
    public enum MelodyPitchMode
    {
        /// <summary>その小節の和音の根音からのスケール度数(どの進行にも自動で合う)</summary>
        ChordRelative = 0,
        /// <summary>書いたとおり(主音からの半音数)。キーだけ移調する。MIDIから読み込んだメロディはこれ</summary>
        AsWritten = 1,
    }

    /// <summary>
    /// 書いたとおりの和音1つ。音は「主音」からの半音数(主音の位置は 60+主音の音名 = 4オクターブ目)で、低い順。
    /// 一番低い音(notes[0])がベースの音になる(転回形・分数コードもそのまま)。
    /// </summary>
    [Serializable]
    public sealed class WrittenChord
    {
        public int[] notes = Array.Empty<int>();
        /// <summary>おおよその度数(メロディの度数指定や効果音に使う。音は notes で鳴らす)</summary>
        public int degree;
        /// <summary>和音の名前(書いたキーでの表記。確認用)</summary>
        public string label = "";

        public int Bass => notes != null && notes.Length > 0 ? notes[0] : 0;

        public bool SameNotes(WrittenChord other)
        {
            if (other == null || other.notes == null || notes == null || other.notes.Length != notes.Length) return false;
            for (int i = 0; i < notes.Length; i++) if (notes[i] != other.notes[i]) return false;
            return true;
        }
    }

    /// <summary>コード進行の素材。度数は現在のスケール上の和音の根音(0=I, 3=IV, 4=V, 5=vi …)</summary>
    [Serializable]
    public sealed class ProgressionMaterial
    {
        public string name = "進行";
        /// <summary>1小節に1和音</summary>
        public int[] degrees = { 0, 4, 5, 3 };
        public ChordFlavor[] flavors = { ChordFlavor.Triad, ChordFlavor.Triad, ChordFlavor.Triad, ChordFlavor.Triad };
        /// <summary>合う Valence の範囲</summary>
        public FitRange valence = new FitRange(-1f, 1f);
        /// <summary>
        /// true なら、この進行は書いたスケール(scale)で鳴らす(MIDIから読み込んだ進行)。
        /// false なら Valence で決まるスケール(リディアン〜フリジアン)で鳴らす。
        /// </summary>
        public bool useOwnScale = false;
        public ScaleMode scale = ScaleMode.Ionian;

        /// <summary>
        /// true なら、書いた和音(chords)をそのまま鳴らす(キーに合わせて移調だけする)。
        /// スケールの外の和音(借りてきた和音)や、6の和音・分数コードもそのまま鳴る。
        /// </summary>
        public bool asWritten = false;
        /// <summary>書いた和音。半小節ごと(小節数×2 個)。前半と後半が同じなら同じ内容が2つ並ぶ</summary>
        public WrittenChord[] chords = Array.Empty<WrittenChord>();
    }

    /// <summary>
    /// リズムの素材(ドラム/ベース/アルペジオのステップシーケンス)。
    /// パターンは16文字で1小節。16×n文字にすると n 小節のパターンになる。
    /// </summary>
    [Serializable]
    public sealed class RhythmMaterial
    {
        public string name = "リズム";
        public string kick = "x.......x.......";
        public string snare = "....x.......x...";
        public string hat = "..o...o...o...o.";
        /// <summary>ベース素材(BassMaterial)が無いときに使う簡易ベース('x'=根音 'f'=5度 'o'=オクターブ上)</summary>
        public string bass = "x.......x.......";
        public int arpRate = 2;
        /// <summary>合う Arousal の範囲</summary>
        public FitRange arousal = new FitRange(-1f, 1f);
    }

    /// <summary>メロディの断片(モチーフ)の素材</summary>
    [Serializable]
    public sealed class MotifMaterial
    {
        public string name = "モチーフ";
        public MelodyPitchMode pitchMode = MelodyPitchMode.ChordRelative;
        public MotifNote[] notes = Array.Empty<MotifNote>();
        /// <summary>何小節でひと回りか(0 なら進行の長さに合わせる)</summary>
        public int lengthBars = 0;
        /// <summary>このメロディに合うコード進行の名前(空なら制限なし)。書いたとおりのメロディが濁らないように使う</summary>
        public string[] compatibleProgressions = Array.Empty<string>();
        /// <summary>合う Valence の範囲</summary>
        public FitRange valence = new FitRange(-1f, 1f);
        /// <summary>合う Arousal の範囲</summary>
        public FitRange arousal = new FitRange(-1f, 1f);

        public bool IsCompatibleWith(string progressionName)
        {
            if (compatibleProgressions == null || compatibleProgressions.Length == 0) return true;
            foreach (var n in compatibleProgressions)
                if (!string.IsNullOrEmpty(n) && n.Trim() == progressionName) return true;
            return false;
        }
    }

    /// <summary>
    /// ベースラインの素材。音の高さは「その小節の和音の根音からの半音数」なので、どの進行にも合う。
    /// (MIDIから読み込むときは、各小節の最初の音をその小節の根音とみなす)
    /// </summary>
    [Serializable]
    public sealed class BassMaterial
    {
        public string name = "ベース";
        public MotifNote[] notes = Array.Empty<MotifNote>();
        /// <summary>何小節でひと回りか</summary>
        public int lengthBars = 1;
        /// <summary>合う Arousal の範囲</summary>
        public FitRange arousal = new FitRange(-1f, 1f);
    }

    /// <summary>ドラムMIDIのノート番号と楽器の対応(独自の配置に合わせて設定する)</summary>
    [Serializable]
    public sealed class DrumMap
    {
        public int[] kick = { 36, 35 };
        public int[] snare = { 38, 40, 37 };
        public int[] hat = { 42, 44, 46 };

        public static bool Contains(int[] list, int note)
        {
            if (list == null) return false;
            foreach (var n in list) if (n == note) return true;
            return false;
        }
    }

    /// <summary>素材一式。ScriptableObject(ComposerConfig)に入れて Inspector で追加・編集する。</summary>
    [Serializable]
    public sealed class MaterialSet
    {
        public List<ProgressionMaterial> progressions = new List<ProgressionMaterial>();
        public List<RhythmMaterial> rhythms = new List<RhythmMaterial>();
        public List<MotifMaterial> motifs = new List<MotifMaterial>();
        public List<BassMaterial> basses = new List<BassMaterial>();
    }
}
