using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;

namespace EmotionComposer.Music.Logging
{
    /// <summary>1プレイぶんの記録</summary>
    public sealed class SessionRecord
    {
        public DateTime time;
        public string sessionId = "";
        /// <summary>「合っているか」の答え(1〜5)。0 = 答えなかった</summary>
        public int rating;
        public EmotionState state;
        public double baselineSeconds;
        public SongPlan plan;
        public readonly List<AnswerRecord> answers = new List<AnswerRecord>();
    }

    /// <summary>
    /// プレイの記録を CSV の1行にする/読む(UnityEngine非依存)。
    /// Excel で開けるよう、ファイルは UTF-8(BOM付き)で書くこと。
    /// </summary>
    public static class SessionCsv
    {
        public const int QuestionColumns = 9;
        private static readonly string[] KeyNames = { "C", "D♭", "D", "E♭", "E", "F", "F#", "G", "A♭", "A", "B♭", "B" };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static readonly string[] FixedColumns =
        {
            "日時", "ID", "合っているか(1-5)", "快さ", "高ぶり", "強さ", "確信度", "基準の回答時間(秒)",
            "キー", "スケール", "BPM", "コード進行", "メロディ", "リズム", "ベース",
        };

        public static string Header()
        {
            var cols = new List<string>(FixedColumns);
            for (int i = 1; i <= QuestionColumns; i++)
            {
                cols.Add($"Q{i}の軸");
                cols.Add($"Q{i}の答え(1-9)");
                cols.Add($"Q{i}の時間(秒)");
            }
            return Join(cols);
        }

        public static string Row(SessionRecord r)
        {
            var p = r.plan;
            var cols = new List<string>
            {
                r.time.ToString("yyyy-MM-dd HH:mm:ss", Inv),
                r.sessionId,
                r.rating > 0 ? r.rating.ToString(Inv) : "",
                F(r.state.Valence), F(r.state.Arousal), F(r.state.Dominance), F(r.state.Confidence),
                r.baselineSeconds.ToString("0.00", Inv),
                p != null ? KeyNames[((p.rootMidi % 12) + 12) % 12] : "",
                p != null ? p.mode.ToString() : "",
                p != null ? p.bpm.ToString("0", Inv) : "",
                p?.progressionName ?? "", p?.melodyName ?? "", p?.rhythmName ?? "", p?.bassName ?? "",
            };
            for (int i = 0; i < QuestionColumns; i++)
            {
                if (i < r.answers.Count)
                {
                    var a = r.answers[i];
                    cols.Add(a.Axis.ToString());
                    cols.Add(a.Value.ToString(Inv));
                    cols.Add(a.Seconds.ToString("0.000", Inv));
                }
                else
                {
                    cols.Add("");
                    cols.Add("");
                    cols.Add("");
                }
            }
            return Join(cols);
        }

        private static string F(float v) => v.ToString("0.000", Inv);

        private static string Join(List<string> cols)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < cols.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(cols[i]));
            }
            return sb.ToString();
        }

        /// <summary>カンマ・引用符・改行を含むときは "" で囲む</summary>
        public static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>CSV の1行を列に分ける("" で囲まれた列にも対応)</summary>
        public static List<string> ParseLine(string line)
        {
            var cols = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else quoted = false;
                    }
                    else sb.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { cols.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            cols.Add(sb.ToString());
            return cols;
        }

        public static bool TryFloat(string s, out float v) => float.TryParse(s, NumberStyles.Float, Inv, out v);
    }
}
