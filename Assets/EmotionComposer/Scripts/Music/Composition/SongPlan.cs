using System;
using EmotionComposer.Music.Synth;

namespace EmotionComposer.Music.Composition
{
    /// <summary>曲の層。回答するたびに先頭から1つずつ増える。</summary>
    public enum MusicLayer
    {
        Pad = 0,
        Bass = 1,
        Drums = 2,
        Melody = 3,
        Arpeggio = 4,
        HiHat = 5,
        Counter = 6,
        HighPad = 7,
        Finish = 8,
    }

    /// <summary>
    /// メロディ/ベースの1音。
    /// ・degree  :和音の根音からのスケール度数(0=根音, 2=3度, 4=5度)。ChordRelative のメロディで使う
    /// ・semitone:半音数。書いたとおりのメロディでは主音から、ベースでは和音の根音から
    /// </summary>
    [Serializable]
    public struct MotifNote
    {
        /// <summary>ループ内の何小節目か</summary>
        public int bar;
        /// <summary>小節内の位置(16分音符単位 0〜15)</summary>
        public int step;
        public int degree;
        /// <summary>長さ(16分音符単位)</summary>
        public int length;
        public float velocity;
        public int semitone;

        public MotifNote(int bar, int step, int degree, int length, float velocity = 0.8f)
        {
            this.bar = bar; this.step = step; this.degree = degree; this.length = length; this.velocity = velocity;
            semitone = 0;
        }

        /// <summary>半音数で指定する音(MIDIから読み込んだ音)</summary>
        public static MotifNote FromSemitone(int bar, int step, int semitone, int length, float velocity) =>
            new MotifNote(bar, step, 0, length, velocity) { semitone = semitone };
    }

    /// <summary>
    /// 1曲ぶんの設計図。MusicComposer(M4)が感情から作り、MusicSequencer が鳴らす。
    /// 小節の頭で別の SongPlan に差し替えると、テンポ・調・進行が切り替わる。
    /// </summary>
    public sealed class SongPlan
    {
        public const int StepsPerBar = 16;
        public const int LayerCount = 9;

        public double bpm = 100.0;
        /// <summary>主音のMIDI番号(例: 60=C4)</summary>
        public int rootMidi = 60;
        public ScaleMode mode = ScaleMode.Ionian;

        /// <summary>小節ごとの和音の根音の度数(0=I, 3=IV, 4=V, 5=vi …)</summary>
        public int[] progression = { 0, 4, 5, 3 };
        /// <summary>小節ごとの和音の響き</summary>
        public ChordFlavor[] flavors = { ChordFlavor.Triad, ChordFlavor.Triad, ChordFlavor.Triad, ChordFlavor.Triad };

        /// <summary>
        /// 書いたとおりの和音(半小節ごと、小節数×2 個)。null なら progression と flavors から組み立てる。
        /// 音は rootMidi + padOctave*12 + writtenShift + 半音数 で鳴らす。
        /// </summary>
        public WrittenChord[] writtenChords;
        /// <summary>書いた和音の音域を整えるためのずらし(半音。12の倍数)</summary>
        public int writtenShift;

        // ---- リズム(16文字: 'x'=強, 'o'=普通, 'g'=弱, '.'=休み) ----
        public string kick = "x.......x.x.....";
        public string snare = "....x.......x...";
        public string hat = "..o...o...o...o.";
        /// <summary>ベース('x'=根音, 'f'=5度, 'o'=1オクターブ上, '.'=休み)</summary>
        public string bass = "x.....x.x.....f.";

        /// <summary>アルペジオの間隔(16分音符いくつごとか)</summary>
        public int arpRate = 2;
        public MotifNote[] melody = Array.Empty<MotifNote>();
        public MelodyPitchMode melodyPitchMode = MelodyPitchMode.ChordRelative;
        /// <summary>メロディが何小節でひと回りか(0 なら進行の長さ)</summary>
        public int melodyBars = 0;
        /// <summary>ベースライン(和音の根音からの半音数)。空なら bass の文字パターンを使う</summary>
        public MotifNote[] bassNotes = Array.Empty<MotifNote>();
        public int bassBars = 1;

        // ---- 音色(InstrumentId) ----
        public InstrumentId padPatch = InstrumentId.Pad;
        public InstrumentId bassPatch = InstrumentId.Bass;
        public InstrumentId melodyPatch = InstrumentId.Lead;
        public InstrumentId arpPatch = InstrumentId.Pluck;
        public InstrumentId counterPatch = InstrumentId.Bell;
        public InstrumentId highPadPatch = InstrumentId.Strings;

        // ---- 音域(主音からのオクターブ) ----
        public int bassOctave = -2;
        public int padOctave = 0;
        public int melodyOctave = 1;

        // ---- 表情 ----
        /// <summary>ベースの強さ(Dominance で変わる)</summary>
        public float bassVelocity = 0.75f;
        /// <summary>全体の強さの倍率</summary>
        public float velocityScale = 1f;
        /// <summary>発音タイミングのゆらぎ(ミリ秒)</summary>
        public float humanizeMs = 0f;
        /// <summary>裏の16分を遅らせる量(0〜0.5ステップ)</summary>
        public float swing = 0f;
        /// <summary>ゆらぎなどに使う乱数の種</summary>
        public ulong seed = 1;

        /// <summary>使った素材の名前(記録用)</summary>
        public string progressionName = "", melodyName = "", rhythmName = "", bassName = "";

        /// <summary>開発用の説明(どの素材を選んだか)</summary>
        public string description = "";
        /// <summary>曲全体の音量の補正(倍率)。激しい曲と穏やかな曲の大きさの差を縮める</summary>
        public float outputGain = 1f;

        public int BarsPerLoop => Math.Max(1, progression.Length);
        public double StepSeconds => MusicMath.StepSeconds(bpm);
    }
}
