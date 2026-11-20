using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EmotionComposer.Data;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Midi;
using UnityEditor;
using UnityEngine;
using ScaleMode = EmotionComposer.Music.Composition.ScaleMode;

namespace EmotionComposer.EditorTools.Midi
{
    /// <summary>読み込みの設定</summary>
    [Serializable]
    public sealed class MidiImportOptions
    {
        public MidiMaterialKind kind = MidiMaterialKind.Melody;
        public string name = "";
        /// <summary>キーの主音(0=C … 11=B)</summary>
        public int tonicPc = 0;
        /// <summary>コード進行を書いたスケール(度数の計算に使う)</summary>
        public ScaleMode scale = ScaleMode.Ionian;
        public Vector2 valence = new Vector2(-1f, 1f);
        public Vector2 arousal = new Vector2(-1f, 1f);
        /// <summary>メロディに合うコード進行の名前(カンマ区切り、空なら制限なし)</summary>
        public string compatibleProgressions = "";
        /// <summary>コード進行:書いた和音をそのまま鳴らす(半小節単位)。false なら度数に直す</summary>
        public bool progressionAsWritten = true;
        /// <summary>アルペジオの細かさ(ドラム素材のみ)</summary>
        public int arpRate = 2;
    }

    /// <summary>
    /// MIDIファイルを読み込んで ComposerConfig の素材に追加する処理(画面からも開発用コマンドからも使う)。
    /// </summary>
    public static class MidiImporter
    {
        /// <summary>変換だけ行い、結果の説明を返す(追加はしない)</summary>
        public static object Convert(byte[] data, MidiImportOptions o, DrumMap drumMap, List<string> log)
        {
            var song = MidiFile.Parse(data);
            string name = string.IsNullOrWhiteSpace(o.name) ? "MIDI素材" : o.name.Trim();
            switch (o.kind)
            {
                case MidiMaterialKind.Progression:
                {
                    var p = o.progressionAsWritten
                        ? MidiMaterialConverter.ToProgressionAsWritten(song, o.tonicPc, o.scale, name, log)
                        : MidiMaterialConverter.ToProgression(song, o.tonicPc, o.scale, name, log);
                    p.valence = new FitRange(o.valence.x, o.valence.y);
                    return p;
                }
                case MidiMaterialKind.Melody:
                {
                    var m = MidiMaterialConverter.ToMelody(song, o.tonicPc, name, log);
                    m.valence = new FitRange(o.valence.x, o.valence.y);
                    m.arousal = new FitRange(o.arousal.x, o.arousal.y);
                    m.compatibleProgressions = SplitNames(o.compatibleProgressions);
                    return m;
                }
                case MidiMaterialKind.Drums:
                {
                    var r = MidiMaterialConverter.ToRhythm(song, drumMap, name, log);
                    r.arousal = new FitRange(o.arousal.x, o.arousal.y);
                    r.arpRate = Mathf.Max(1, o.arpRate);
                    return r;
                }
                default:
                {
                    var b = MidiMaterialConverter.ToBass(song, name, log);
                    b.arousal = new FitRange(o.arousal.x, o.arousal.y);
                    return b;
                }
            }
        }

        /// <summary>素材を ComposerConfig に追加する(同じ種類・同じ名前があれば置き換える)</summary>
        public static void AddToConfig(ComposerConfig config, object material)
        {
            Undo.RecordObject(config, "MIDI素材の読み込み");
            var set = config.materials;
            switch (material)
            {
                case ProgressionMaterial p: Replace(set.progressions, p, x => x.name); break;
                case MotifMaterial m: Replace(set.motifs, m, x => x.name); break;
                case RhythmMaterial r: Replace(set.rhythms, r, x => x.name); break;
                case BassMaterial b: Replace(set.basses ??= new List<BassMaterial>(), b, x => x.name); break;
            }
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        private static void Replace<T>(List<T> list, T item, Func<T, string> getName)
        {
            string n = getName(item);
            int i = list.FindIndex(x => x != null && getName(x) == n);
            if (i >= 0) list[i] = item;
            else list.Add(item);
        }

        public static string[] SplitNames(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return Array.Empty<string>();
            var parts = s.Split(new[] { ',', '、' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<string>();
            foreach (var p in parts) if (p.Trim().Length > 0) list.Add(p.Trim());
            return list.ToArray();
        }

        /// <summary>ファイルを読み込んで追加する(開発用コマンド・まとめて読み込み用)</summary>
        public static string ImportFile(string path, MidiImportOptions o, ComposerConfig config)
        {
            var log = new List<string>();
            var material = Convert(File.ReadAllBytes(path), o, config.drumMap, log);
            AddToConfig(config, material);
            return Describe(material) + (log.Count > 0 ? "\n注意: " + string.Join("\n注意: ", log) : "");
        }

        /// <summary>読み込んだ内容の説明(プレビュー用)</summary>
        public static string Describe(object material)
        {
            var sb = new StringBuilder();
            switch (material)
            {
                case ProgressionMaterial p when p.asWritten && p.chords != null && p.chords.Length >= p.degrees.Length * 2:
                    sb.AppendLine($"コード進行「{p.name}」 {p.degrees.Length}小節(書いた和音をそのまま鳴らす)");
                    for (int i = 0; i < p.degrees.Length; i++)
                    {
                        var c1 = p.chords[i * 2];
                        var c2 = p.chords[i * 2 + 1];
                        sb.Append(i == 0 ? "  " : (i % 4 == 0 ? "  " : " | ")).Append(c1?.label);
                        if (c2 != null && !ReferenceEquals(c1, c2) && !c2.SameNotes(c1)) sb.Append(" → ").Append(c2.label);
                        if (i % 4 == 3 && i < p.degrees.Length - 1) sb.AppendLine();
                    }
                    sb.AppendLine();
                    sb.AppendLine("  (→ は3拍目から和音が変わる小節)");
                    break;
                case ProgressionMaterial p:
                    sb.AppendLine($"コード進行「{p.name}」 {p.degrees.Length}小節");
                    for (int i = 0; i < p.degrees.Length; i++)
                        sb.Append(i == 0 ? "  " : " → ").Append(Roman(p.degrees[i])).Append(FlavorText(p.flavors[i]));
                    sb.AppendLine();
                    break;
                case MotifMaterial m:
                    sb.AppendLine($"メロディ「{m.name}」 {m.lengthBars}小節・{m.notes.Length}音(書いたとおりに鳴らす)");
                    if (m.notes.Length > 0)
                    {
                        int lo = int.MaxValue, hi = int.MinValue;
                        foreach (var n in m.notes) { lo = Math.Min(lo, n.semitone); hi = Math.Max(hi, n.semitone); }
                        sb.AppendLine($"  音域: 主音から {lo:+0;-0;0} 〜 {hi:+0;-0;0} 半音");
                    }
                    break;
                case RhythmMaterial r:
                    int bars = Math.Max(1, r.kick.Length / SongPlan.StepsPerBar);
                    sb.AppendLine($"ドラム「{r.name}」 {bars}小節");
                    sb.AppendLine("  キック  " + Bars(r.kick));
                    sb.AppendLine("  スネア  " + Bars(r.snare));
                    sb.AppendLine("  ハイハット " + Bars(r.hat));
                    break;
                case BassMaterial b:
                    sb.AppendLine($"ベース「{b.name}」 {b.lengthBars}小節・{b.notes.Length}音(各小節の最初の音を根音として、どの進行にも合わせる)");
                    break;
            }
            return sb.ToString();
        }

        private static string Bars(string p)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < p.Length; i += SongPlan.StepsPerBar)
                sb.Append(i == 0 ? "" : " | ").Append(p.Substring(i, Math.Min(SongPlan.StepsPerBar, p.Length - i)));
            return sb.ToString();
        }

        private static string Roman(int degree)
        {
            string[] r = { "I", "II", "III", "IV", "V", "VI", "VII" };
            return r[((degree % 7) + 7) % 7];
        }

        private static string FlavorText(ChordFlavor f)
        {
            var s = "";
            if ((f & ChordFlavor.Sus2) != 0) s += "sus2";
            if ((f & ChordFlavor.Sus4) != 0) s += "sus4";
            if ((f & ChordFlavor.Seventh) != 0) s += "7";
            if ((f & ChordFlavor.Ninth) != 0) s += "(9)";
            return s;
        }

        public static string ToNoteList(int[] notes) => notes == null ? "" : string.Join(", ", notes);

        public static int[] ParseNoteList(string s)
        {
            var list = new List<int>();
            foreach (var p in SplitNames(s))
                if (int.TryParse(p, out int v) && v >= 0 && v <= 127) list.Add(v);
            return list.ToArray();
        }
    }
}
