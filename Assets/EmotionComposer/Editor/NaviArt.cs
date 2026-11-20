using System.Collections.Generic;
using System.IO;
using EmotionComposer.Data;
using UnityEditor;
using UnityEngine;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// Assets/EmotionComposer/Art/Navi に置いた絵を、名前から DialogueConfig の「表情」に自動で登録する。
    /// 名前の決まり(大文字小文字は自由):
    ///   表情名.png            … ふだんの絵(例: 通常.png, 笑顔.png)
    ///   表情名_blink.png      … 目を閉じた絵
    ///   表情名_talk.png       … 口を開けた絵
    ///   表情名_talkblink.png  … 口を開けて目を閉じた絵
    /// </summary>
    public static class NaviArtAssigner
    {
        public const string NaviDir = SamArtAssigner.ArtDir + "/Navi";
        private const string DialoguePath = "Assets/EmotionComposer/Settings/DialogueConfig.asset";

        [MenuItem("Tools/EmotionComposer/ナビの絵を割り当て直す")]
        private static void AssignMenu() => Assign(true);

        public static int Assign(bool log)
        {
            if (!AssetDatabase.IsValidFolder(NaviDir)) return 0;
            var dialogue = AssetDatabase.LoadAssetAtPath<DialogueConfig>(DialoguePath);
            if (dialogue == null) return 0;

            int count = 0;
            var problems = new List<string>();
            var seen = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { NaviDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!seen.Add(path)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) { problems.Add(name + "(Sprite になっていません)"); continue; }

                string expr = name, kind = "";
                int us = name.LastIndexOf('_');
                if (us > 0)
                {
                    string suffix = name.Substring(us + 1).ToLowerInvariant();
                    if (suffix == "blink" || suffix == "talk" || suffix == "talkblink")
                    {
                        expr = name.Substring(0, us);
                        kind = suffix;
                    }
                }
                var e = dialogue.GetOrAddExpression(expr);
                switch (kind)
                {
                    case "blink": e.blink = sprite; break;
                    case "talk": e.talk = sprite; break;
                    case "talkblink": e.talkBlink = sprite; break;
                    default: e.sprite = sprite; break;
                }
                count++;
            }

            // 絵が1枚もないまま残った「通常」を、絵のある表情より後ろに回す(基本の表情が空にならないように)
            var list = dialogue.expressions;
            if (list.Count > 1 && list[0] != null && list[0].sprite == null && list[0].blink == null && list[0].talk == null)
            {
                var empty = list[0];
                list.RemoveAt(0);
                list.Add(empty);
            }

            EditorUtility.SetDirty(dialogue);
            AssetDatabase.SaveAssets();
            if (log)
            {
                Debug.Log($"[ナビの絵] {count} 枚を割り当てました。表情: " + string.Join("、", Names(dialogue)));
                if (problems.Count > 0) Debug.LogWarning("[ナビの絵] 読み込めない画像があります:\n" + string.Join("\n", problems));
            }
            return count;
        }

        private static IEnumerable<string> Names(DialogueConfig d)
        {
            foreach (var e in d.expressions) if (e != null) yield return e.name;
        }
    }

    /// <summary>台詞の「表情」を、登録した表情名のプルダウンで選べるようにする。</summary>
    [CustomPropertyDrawer(typeof(DialogueConfig.Line))]
    internal sealed class DialogueLineDrawer : PropertyDrawer
    {
        private const float TextHeight = 52f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight, gap = EditorGUIUtility.standardVerticalSpacing;
            return line + gap + TextHeight + gap + line + gap + line + 6f;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight, gap = EditorGUIUtility.standardVerticalSpacing;
            var text = property.FindPropertyRelative("text");
            var expr = property.FindPropertyRelative("expression");
            var motion = property.FindPropertyRelative("motion");

            var r = new Rect(position.x, position.y, position.width, line);
            EditorGUI.LabelField(r, label, EditorStyles.boldLabel);
            r.y += line + gap;

            var tr = new Rect(r.x, r.y, r.width, TextHeight);
            text.stringValue = EditorGUI.TextArea(tr, text.stringValue, EditorStyles.textArea);
            r.y += TextHeight + gap;

            // 表情のプルダウン(先頭は「基本の表情」)
            var names = new List<string> { "(基本の表情)" };
            var config = property.serializedObject.targetObject as DialogueConfig;
            if (config != null && config.expressions != null)
                foreach (var e in config.expressions)
                    if (e != null && !string.IsNullOrEmpty(e.name) && !names.Contains(e.name)) names.Add(e.name);
            int current = string.IsNullOrEmpty(expr.stringValue) ? 0 : names.IndexOf(expr.stringValue);
            if (current < 0)
            {
                names.Add(expr.stringValue + "(見つかりません)");
                current = names.Count - 1;
            }
            int picked = EditorGUI.Popup(r, "表情", current, names.ToArray());
            if (picked != current) expr.stringValue = picked == 0 ? "" : names[picked];
            r.y += line + gap;

            EditorGUI.PropertyField(r, motion, new GUIContent("動き"));
        }
    }
}
