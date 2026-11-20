using EmotionComposer.Data;
using UnityEditor;
using UnityEngine;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// Assets/EmotionComposer/Art/UI に置いた絵を、名前から UiArt.asset に自動で割り当てる。
    ///   bg_common / bg_title / bg_intro / bg_question / bg_composing / bg_result … 背景
    ///   btn_start / btn_confirm / btn_play / btn_stop / btn_restart / btn_skip   … ボタン
    ///     (後ろに _hover を付けるとマウスを乗せたとき、_pressed を付けると押したときの絵)
    ///   star_on / star_off … 評価の星
    /// </summary>
    public static class UiArtAssigner
    {
        public const string UiDir = SamArtAssigner.ArtDir + "/UI";
        private const string AssetPath = "Assets/EmotionComposer/Settings/UiArt.asset";
        private const string GameConfigPath = "Assets/EmotionComposer/Settings/GameConfig.asset";

        /// <summary>UiArt.asset を読み込む(なければ作る)。GameConfig にもつなぐ。</summary>
        public static UiArtConfig GetOrCreate()
        {
            var art = AssetDatabase.LoadAssetAtPath<UiArtConfig>(AssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<UiArtConfig>();
                AssetDatabase.CreateAsset(art, AssetPath);
                AssetDatabase.SaveAssets();
            }
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config != null && config.uiArt == null)
            {
                config.uiArt = art;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            return art;
        }

        [MenuItem("Tools/EmotionComposer/画面の部品の絵を割り当て直す")]
        private static void AssignMenu() => Assign(true);

        public static int Assign(bool log)
        {
            if (!AssetDatabase.IsValidFolder(UiDir)) return 0;
            var art = GetOrCreate();
            int count = 0;
            var unknown = new System.Collections.Generic.List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;
                if (Apply(art, name, sprite)) count++;
                else unknown.Add(name);
            }
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            if (log)
            {
                Debug.Log($"[画面の部品の絵] {count} 枚を割り当てました。");
                if (unknown.Count > 0)
                    Debug.LogWarning("[画面の部品の絵] 名前から場所がわからない画像があります(例: bg_title, btn_start, btn_start_hover, star_on):\n" +
                                     string.Join("\n", unknown));
            }
            return count;
        }

        private static bool Apply(UiArtConfig art, string name, Sprite sprite)
        {
            switch (name)
            {
                case "star_on": art.starOn = sprite; return true;
                case "star_off": art.starOff = sprite; return true;
                case "bg_common": art.backgroundCommon = sprite; return true;
                case "bg_title": art.backgroundTitle = sprite; return true;
                case "bg_intro": art.backgroundIntro = sprite; return true;
                case "bg_question": art.backgroundQuestion = sprite; return true;
                case "bg_composing": art.backgroundComposing = sprite; return true;
                case "bg_result": art.backgroundResult = sprite; return true;
            }
            if (!name.StartsWith("btn_")) return false;
            string rest = name.Substring(4);
            string state = "";
            if (rest.EndsWith("_hover")) { state = "hover"; rest = rest.Substring(0, rest.Length - 6); }
            else if (rest.EndsWith("_pressed")) { state = "pressed"; rest = rest.Substring(0, rest.Length - 8); }
            UiArtConfig.ButtonArt b;
            switch (rest)
            {
                case "start": b = art.startButton; break;
                case "confirm": b = art.confirmButton; break;
                case "play": b = art.playButton; break;
                case "stop": b = art.stopButton; break;
                case "restart": b = art.restartButton; break;
                case "skip": b = art.skipButton; break;
                default: return false;
            }
            if (b == null) return false;
            if (state == "hover") b.hover = sprite;
            else if (state == "pressed") b.pressed = sprite;
            else b.normal = sprite;
            return true;
        }
    }
}
