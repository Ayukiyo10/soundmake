using System;
using System.Collections.Generic;
using System.IO;
using EmotionComposer.Data;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Midi;
using UnityEditor;
using UnityEngine;
using ScaleMode = EmotionComposer.Music.Composition.ScaleMode;

namespace EmotionComposer.EditorTools.Midi
{
    /// <summary>
    /// Tools/MIDI素材の読み込み
    /// パートごとのMIDIファイル(コード進行・メロディ・ドラム・ベース)を作曲の素材として ComposerConfig に追加する。
    /// </summary>
    public sealed class MidiImportWindow : EditorWindow
    {
        private const string ComposerConfigPath = "Assets/EmotionComposer/Settings/ComposerConfig.asset";
        private static readonly string[] KindLabels = { "コード進行", "メロディ", "ドラム", "ベース" };
        private static readonly string[] ScaleLabels = { "長調 (Ionian)", "ドリアン", "フリジアン", "リディアン", "ミクソリディアン", "短調 (Aeolian)", "和声的短音階" };
        private static readonly string[] ArpLabels = { "16分音符", "8分音符", "4分音符" };
        private static readonly int[] ArpValues = { 1, 2, 4 };

        [SerializeField] private string filePath = "";
        [SerializeField] private MidiImportOptions options = new MidiImportOptions();
        [SerializeField] private ComposerConfig config;
        private string _preview = "";
        private readonly List<string> _log = new List<string>();
        private object _converted;
        private Vector2 _scroll;
        private string _kickText, _snareText, _hatText;

        [MenuItem("Tools/MIDI素材の読み込み")]
        public static void Open()
        {
            var w = GetWindow<MidiImportWindow>("MIDI素材の読み込み");
            w.minSize = new Vector2(460, 560);
        }

        private void OnEnable()
        {
            if (config == null) config = AssetDatabase.LoadAssetAtPath<ComposerConfig>(ComposerConfigPath);
            LoadDrumTexts();
        }

        private void LoadDrumTexts()
        {
            var map = config != null ? config.drumMap : new DrumMap();
            _kickText = MidiImporter.ToNoteList(map.kick);
            _snareText = MidiImporter.ToNoteList(map.snare);
            _hatText = MidiImporter.ToNoteList(map.hat);
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.HelpBox(
                "パートごとのMIDIファイルを、作曲の素材として追加します。4/4拍子・16分音符単位で読み込みます。\n" +
                "・コード進行:1小節に1和音(最低音を根音とします)\n" +
                "・メロディ:書いたとおりに鳴らします(キーだけ曲に合わせて移調)\n" +
                "・ドラム:下の「ドラムの配置」のノート番号で振り分けます\n" +
                "・ベース:各小節の最初の音を根音とみなし、どの進行にも合わせます",
                MessageType.Info);

            config = (ComposerConfig)EditorGUILayout.ObjectField("追加先", config, typeof(ComposerConfig), false);

            // ---- ファイル ----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("MIDIファイル", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(filePath) ? "(未選択)" : filePath, GUILayout.Height(18));
                if (GUILayout.Button("選ぶ…", GUILayout.Width(70)))
                {
                    string p = EditorUtility.OpenFilePanelWithFilters("MIDIファイルを選ぶ", Path.GetDirectoryName(filePath) ?? "", new[] { "MIDI", "mid,midi" });
                    if (!string.IsNullOrEmpty(p)) SetFile(p);
                }
            }
            HandleDragAndDrop();

            // ---- 設定 ----
            EditorGUI.BeginChangeCheck();
            options.kind = (MidiMaterialKind)EditorGUILayout.Popup("種類", (int)options.kind, KindLabels);
            options.name = EditorGUILayout.TextField("素材の名前", options.name);

            if (options.kind == MidiMaterialKind.Progression || options.kind == MidiMaterialKind.Melody)
            {
                options.tonicPc = EditorGUILayout.Popup("キーの主音", options.tonicPc, MidiMaterialConverter.NoteNames);
            }
            if (options.kind == MidiMaterialKind.Progression)
            {
                options.scale = (ScaleMode)EditorGUILayout.Popup("書いたスケール", (int)options.scale, ScaleLabels);
                options.progressionAsWritten = EditorGUILayout.Toggle(
                    new GUIContent("書いた和音をそのまま鳴らす", "オン(おすすめ):書いた和音をキーに合わせて移調するだけで鳴らします。スケールの外の和音・6の和音・分数コード、3拍目からの和音の変化もそのまま使えます。\nオフ:度数に直して、選んだスケールで組み立て直します(1小節1和音。感情による sus や9度の味付けが入ります)"),
                    options.progressionAsWritten);
            }
            if (options.kind == MidiMaterialKind.Progression || options.kind == MidiMaterialKind.Melody)
            {
                RangeField("合う快さ (Valence)", ref options.valence);
            }
            if (options.kind != MidiMaterialKind.Progression)
            {
                RangeField("合う高ぶり (Arousal)", ref options.arousal);
            }
            if (options.kind == MidiMaterialKind.Melody)
            {
                options.compatibleProgressions = EditorGUILayout.TextField(
                    new GUIContent("合うコード進行の名前", "カンマ区切り。空ならどの進行とも組み合わせます。書いたとおりのメロディが濁らないよう、合う進行を指定してください"),
                    options.compatibleProgressions);
                if (config != null && config.materials.progressions.Count > 0)
                {
                    var names = new List<string>();
                    foreach (var p in config.materials.progressions) names.Add(p.name);
                    EditorGUILayout.LabelField("  登録済みの進行: " + string.Join(", ", names), EditorStyles.wordWrappedMiniLabel);
                }
            }
            if (options.kind == MidiMaterialKind.Drums)
            {
                int idx = Mathf.Max(0, Array.IndexOf(ArpValues, options.arpRate));
                options.arpRate = ArpValues[EditorGUILayout.Popup("アルペジオの細かさ", idx, ArpLabels)];

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("ドラムの配置(ノート番号、カンマ区切り)", EditorStyles.boldLabel);
                _kickText = EditorGUILayout.TextField("キック", _kickText);
                _snareText = EditorGUILayout.TextField("スネア", _snareText);
                _hatText = EditorGUILayout.TextField("ハイハット", _hatText);
                if (GUILayout.Button("この配置を保存") && config != null)
                {
                    Undo.RecordObject(config, "ドラムの配置");
                    config.drumMap.kick = MidiImporter.ParseNoteList(_kickText);
                    config.drumMap.snare = MidiImporter.ParseNoteList(_snareText);
                    config.drumMap.hat = MidiImporter.ParseNoteList(_hatText);
                    EditorUtility.SetDirty(config);
                    AssetDatabase.SaveAssets();
                }
            }
            if (EditorGUI.EndChangeCheck()) RefreshPreview();

            // ---- プレビューと追加 ----
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("読み込み結果", EditorStyles.boldLabel);
            if (GUILayout.Button("読み込み結果を更新")) RefreshPreview();
            EditorGUILayout.TextArea(_preview, EditorStyles.wordWrappedLabel);
            foreach (var l in _log) EditorGUILayout.HelpBox(l, MessageType.Warning);

            using (new EditorGUI.DisabledScope(_converted == null || config == null))
            {
                if (GUILayout.Button("素材として追加(同じ名前は上書き)", GUILayout.Height(32)))
                {
                    RefreshPreview();
                    if (_converted != null)
                    {
                        MidiImporter.AddToConfig(config, _converted);
                        ShowNotification(new GUIContent($"「{options.name}」を追加しました"));
                    }
                }
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("フォルダ内のMIDIをまとめて読み込む…")) ImportFolder();
            EditorGUILayout.LabelField(
                "まとめて読み込むときは、ファイル名で種類を判定します(prog/chord=進行、mel=メロディ、drum/rhythm=ドラム、bass=ベース)。キーや範囲は上の設定を使います。",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.EndScrollView();
        }

        private static void RangeField(string label, ref Vector2 range)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                float min = range.x, max = range.y;
                EditorGUILayout.PrefixLabel(label);
                min = EditorGUILayout.FloatField(min, GUILayout.Width(44));
                EditorGUILayout.MinMaxSlider(ref min, ref max, -1f, 1f);
                max = EditorGUILayout.FloatField(max, GUILayout.Width(44));
                range = new Vector2(Mathf.Clamp(Mathf.Min(min, max), -1f, 1f), Mathf.Clamp(Mathf.Max(min, max), -1f, 1f));
            }
        }

        private void HandleDragAndDrop()
        {
            var rect = GUILayoutUtility.GetRect(0, 36, GUILayout.ExpandWidth(true));
            GUI.Box(rect, "ここにMIDIファイルをドラッグ&ドロップ", EditorStyles.helpBox);
            var e = Event.current;
            if (!rect.Contains(e.mousePosition)) return;
            if (e.type == EventType.DragUpdated || e.type == EventType.DragPerform)
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    foreach (var p in DragAndDrop.paths)
                    {
                        if (p.EndsWith(".mid", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".midi", StringComparison.OrdinalIgnoreCase))
                        {
                            SetFile(p);
                            break;
                        }
                    }
                }
                e.Use();
            }
        }

        private void SetFile(string path)
        {
            filePath = path;
            string baseName = Path.GetFileNameWithoutExtension(path);
            options.kind = MidiMaterialConverter.GuessKind(baseName);
            options.name = baseName;
            RefreshPreview();
            Repaint();
        }

        private DrumMap CurrentDrumMap() => new DrumMap
        {
            kick = MidiImporter.ParseNoteList(_kickText),
            snare = MidiImporter.ParseNoteList(_snareText),
            hat = MidiImporter.ParseNoteList(_hatText),
        };

        private void RefreshPreview()
        {
            _log.Clear();
            _converted = null;
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                _preview = "MIDIファイルを選んでください。";
                return;
            }
            try
            {
                _converted = MidiImporter.Convert(File.ReadAllBytes(filePath), options, CurrentDrumMap(), _log);
                _preview = MidiImporter.Describe(_converted);
            }
            catch (Exception ex)
            {
                _preview = "読み込めませんでした: " + ex.Message;
            }
        }

        private void ImportFolder()
        {
            if (config == null) return;
            string dir = EditorUtility.OpenFolderPanel("MIDIファイルの入ったフォルダ", "", "");
            if (string.IsNullOrEmpty(dir)) return;
            var report = new List<string>();
            foreach (var f in Directory.GetFiles(dir))
            {
                if (!(f.EndsWith(".mid", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".midi", StringComparison.OrdinalIgnoreCase))) continue;
                var o = new MidiImportOptions
                {
                    kind = MidiMaterialConverter.GuessKind(Path.GetFileNameWithoutExtension(f)),
                    name = Path.GetFileNameWithoutExtension(f),
                    tonicPc = options.tonicPc,
                    scale = options.scale,
                    valence = options.valence,
                    arousal = options.arousal,
                    arpRate = options.arpRate,
                };
                try
                {
                    report.Add(MidiImporter.ImportFile(f, o, config));
                }
                catch (Exception ex)
                {
                    report.Add($"{Path.GetFileName(f)}: 読み込めませんでした({ex.Message})");
                }
            }
            _preview = report.Count > 0 ? string.Join("\n", report) : "MIDIファイルが見つかりませんでした。";
            _log.Clear();
        }
    }
}
