using EmotionComposer.Data;
using UnityEditor;
using UnityEngine;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// Assets/EmotionComposer/Audio に置いた曲を、名前から GameConfig の BGM に自動で割り当てる。
    ///   bgm_title … タイトル画面の曲
    ///   bgm_intro … 会話画面の曲(なければタイトルの曲を続けて流す)
    /// </summary>
    public static class BgmAssigner
    {
        public const string AudioDir = "Assets/EmotionComposer/Audio";
        private const string GameConfigPath = "Assets/EmotionComposer/Settings/GameConfig.asset";

        [MenuItem("Tools/EmotionComposer/BGMを割り当て直す")]
        private static void AssignMenu() => Assign(true);

        public static int Assign(bool log)
        {
            if (!AssetDatabase.IsValidFolder(AudioDir)) return 0;
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config == null) return 0;
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                if (name == "bgm_title") { config.titleBgm = clip; count++; }
                else if (name == "bgm_intro") { config.introBgm = clip; count++; }
            }
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            if (log) Debug.Log($"[BGM] {count} 曲を割り当てました。");
            return count;
        }
    }
}
