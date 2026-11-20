using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EmotionComposer.Music.Logging;
using UnityEditor;
using UnityEngine;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// プレイの記録(CSV)を集計して、素材や気持ちの範囲ごとに「合っているか」の平均を見る。
    /// 合わないと答えられやすい素材は、ComposerConfig の「合う快さ/高ぶり」の範囲を見直す手がかりになる。
    /// </summary>
    public sealed class SessionReportWindow : EditorWindow
    {
        private const string MenuPath = "Tools/EmotionComposer/合っているかの集計";
        private const int MinCountForHint = 3;

        private string _path;
        private string _report = "";
        private Vector2 _scroll;

        [MenuItem(MenuPath)]
        private static void Open()
        {
            var w = GetWindow<SessionReportWindow>("合っているかの集計");
            w.minSize = new Vector2(520, 420);
            w._path = DefaultPath();
            w.Reload();
        }

        private static string DefaultPath() => Path.Combine(Application.persistentDataPath, "Logs", "sessions.csv");

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "結果画面の「この曲は、いまの気持ちに合っていましたか？」(1〜5)を集計します。\n" +
                "平均が低い素材は、ComposerConfig の「合う快さ/高ぶり」の範囲を見直す候補です。" +
                "「合う」と答えた人と「合わない」と答えた人の気持ちの平均を比べると、範囲をどちらにずらすとよいかの目安になります。",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.SelectableLabel(_path ?? "", GUILayout.Height(18));
                if (GUILayout.Button("ほかのCSV…", GUILayout.Width(90)))
                {
                    string p = EditorUtility.OpenFilePanel("記録ファイルを選ぶ", Path.GetDirectoryName(_path ?? DefaultPath()) ?? "", "csv");
                    if (!string.IsNullOrEmpty(p))
                    {
                        _path = p;
                        Reload();
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("読み直す")) Reload();
                if (GUILayout.Button("フォルダを開く"))
                {
                    string dir = Path.GetDirectoryName(_path ?? DefaultPath());
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                        EditorUtility.RevealInFinder(dir + Path.DirectorySeparatorChar);
                    }
                }
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.TextArea(_report, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        private void Reload()
        {
            if (string.IsNullOrEmpty(_path)) _path = DefaultPath();
            if (!File.Exists(_path))
            {
                _report = "まだ記録がありません。ゲームを最後(結果画面)まで遊んで「もう一度遊ぶ」を押すか、ゲームを終えると1行書かれます。";
                return;
            }
            try
            {
                _report = Build(File.ReadAllLines(_path, Encoding.UTF8));
            }
            catch (IOException e)
            {
                _report = "読み込めませんでした: " + e.Message;
            }
        }

        private sealed class Stat
        {
            public int count, rated, sum, good, bad;
            public float goodV, goodA, badV, badA;

            public void Add(int rating, float v, float a)
            {
                count++;
                if (rating <= 0) return;
                rated++;
                sum += rating;
                if (rating >= 4) { good++; goodV += v; goodA += a; }
                if (rating <= 2) { bad++; badV += v; badA += a; }
            }

            public string Text()
            {
                if (rated == 0) return $"{count}回(答えなし)";
                var sb = new StringBuilder($"{count}回  平均 {(float)sum / rated:0.0}  合う(4-5) {good}・合わない(1-2) {bad}");
                if (good > 0) sb.Append($"\n      合うと答えた人の気持ち: 快さ {goodV / good:+0.00;-0.00} / 高ぶり {goodA / good:+0.00;-0.00}");
                if (bad > 0) sb.Append($"\n      合わないと答えた人の気持ち: 快さ {badV / bad:+0.00;-0.00} / 高ぶり {badA / bad:+0.00;-0.00}");
                return sb.ToString();
            }
        }

        /// <summary>CSV の行から集計の文章を作る</summary>
        public static string Build(string[] lines)
        {
            if (lines.Length < 2) return "記録が0件です。";
            var header = SessionCsv.ParseLine(lines[0].TrimStart('﻿'));
            int Col(string name) => header.IndexOf(name);
            int cRating = Col("合っているか(1-5)"), cV = Col("快さ"), cA = Col("高ぶり"), cMode = Col("スケール");
            int cProg = Col("コード進行"), cMel = Col("メロディ"), cRhy = Col("リズム");
            if (cRating < 0 || cV < 0 || cA < 0) return "列の見出しが読めませんでした(このゲームの記録ファイルか確認してください)。";

            var all = new Stat();
            var byProg = new SortedDictionary<string, Stat>();
            var byMel = new SortedDictionary<string, Stat>();
            var byRhy = new SortedDictionary<string, Stat>();
            var byMode = new SortedDictionary<string, Stat>();
            var byArea = new SortedDictionary<string, Stat>();

            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = SessionCsv.ParseLine(lines[i]);
                string Get(int idx) => idx >= 0 && idx < c.Count ? c[idx] : "";
                int.TryParse(Get(cRating), out int rating);
                SessionCsv.TryFloat(Get(cV), out float v);
                SessionCsv.TryFloat(Get(cA), out float a);

                all.Add(rating, v, a);
                Add(byProg, Get(cProg), rating, v, a);
                Add(byMel, Get(cMel), rating, v, a);
                Add(byRhy, Get(cRhy), rating, v, a);
                Add(byMode, Get(cMode), rating, v, a);
                string area = (v >= 0 ? "明るい" : "暗い") + "・" + (a >= 0 ? "高ぶった" : "落ち着いた");
                Add(byArea, area, rating, v, a);
            }

            var sb = new StringBuilder();
            sb.AppendLine("■ 全体");
            sb.AppendLine("  " + all.Text());
            Section(sb, "■ 気持ちの範囲ごと", byArea);
            Section(sb, "■ コード進行ごと", byProg);
            Section(sb, "■ メロディごと", byMel);
            Section(sb, "■ リズムごと", byRhy);
            Section(sb, "■ スケールごと", byMode);

            var hints = new List<string>();
            foreach (var kv in byProg) Hint(hints, "コード進行", kv.Key, kv.Value);
            foreach (var kv in byMel) Hint(hints, "メロディ", kv.Key, kv.Value);
            foreach (var kv in byRhy) Hint(hints, "リズム", kv.Key, kv.Value);
            sb.AppendLine();
            sb.AppendLine("■ 見直す候補(" + MinCountForHint + "回以上答えがあり、平均2.5以下)");
            if (hints.Count == 0) sb.AppendLine("  なし");
            foreach (var h in hints) sb.AppendLine("  " + h);
            return sb.ToString();
        }

        private static void Add(SortedDictionary<string, Stat> d, string key, int rating, float v, float a)
        {
            if (string.IsNullOrEmpty(key)) key = "(なし)";
            if (!d.TryGetValue(key, out var s)) d[key] = s = new Stat();
            s.Add(rating, v, a);
        }

        private static void Section(StringBuilder sb, string title, SortedDictionary<string, Stat> d)
        {
            sb.AppendLine();
            sb.AppendLine(title);
            foreach (var kv in d) sb.AppendLine($"  {kv.Key}: {kv.Value.Text()}");
        }

        private static void Hint(List<string> hints, string kind, string name, Stat s)
        {
            if (s.rated < MinCountForHint || (float)s.sum / s.rated > 2.5f) return;
            hints.Add($"{kind}「{name}」 平均 {(float)s.sum / s.rated:0.0}(合う範囲を、合うと答えた人の気持ちに近づけると改善するかもしれません)");
        }
    }
}
