using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using UnityEditor;
using UnityEngine;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// Assets/EmotionComposer/Art/SAM に置いた画像を、名前から SamArt.asset に自動で割り当てる。
    /// 名前の決まり(大文字小文字・拡張子は自由):
    ///   valence_1 〜 valence_9 / arousal_1 〜 arousal_9 / dominance_1 〜 dominance_9
    ///   奇数(1,3,5,7,9)= 人形、偶数(2,4,6,8)= 間の点、dot = 全部の軸で共通の点
    /// </summary>
    public static class SamArtAssigner
    {
        public const string ArtDir = "Assets/EmotionComposer/Art";
        public const string SamDir = ArtDir + "/SAM";
        private const string AssetPath = "Assets/EmotionComposer/Settings/SamArt.asset";
        private const string GameConfigPath = "Assets/EmotionComposer/Settings/GameConfig.asset";

        private static readonly Regex NamePattern =
            new Regex(@"^(valence|arousal|dominance)[ _\-]?([1-9])$", RegexOptions.IgnoreCase);

        /// <summary>SamArt.asset を読み込む(なければ作る)。GameConfig にもつなぐ。</summary>
        public static SamArtConfig GetOrCreate()
        {
            var art = AssetDatabase.LoadAssetAtPath<SamArtConfig>(AssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<SamArtConfig>();
                AssetDatabase.CreateAsset(art, AssetPath);
                AssetDatabase.SaveAssets();
            }
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config != null && config.samArt == null)
            {
                config.samArt = art;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            return art;
        }

        [MenuItem("Tools/EmotionComposer/SAMの絵を割り当て直す")]
        private static void AssignMenu() => Assign(true);

        /// <summary>Art/SAM の画像を名前で割り当てる。割り当てた枚数を返す。</summary>
        public static int Assign(bool log)
        {
            if (!AssetDatabase.IsValidFolder(SamDir)) return 0;
            var art = GetOrCreate();
            int count = 0;
            var unknown = new List<string>();
            var seen = new HashSet<string>();

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SamDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!seen.Add(path)) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                string name = Path.GetFileNameWithoutExtension(path);
                if (sprite == null)
                {
                    unknown.Add(name + "(Sprite になっていません)");
                    continue;
                }

                string lower = name.ToLowerInvariant();
                if (lower == "dot") { art.sharedDot = sprite; count++; continue; }
                if (lower == "select") { art.selectBackground = sprite; count++; continue; }
                if (lower == "select_dot") { art.selectBackgroundDot = sprite; count++; continue; }
                if (lower.EndsWith("_select"))
                {
                    string ax = lower.Substring(0, lower.Length - 7);
                    if (ax == "valence" || ax == "arousal" || ax == "dominance")
                    {
                        art.Get(ParseAxis(ax)).selectBackground = sprite;
                        count++;
                        continue;
                    }
                }
                var m = NamePattern.Match(name);
                if (!m.Success)
                {
                    unknown.Add(name);
                    continue;
                }
                var axis = ParseAxis(m.Groups[1].Value);
                int value = int.Parse(m.Groups[2].Value);
                art.SetSprite(axis, value, sprite);
                count++;
            }

            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            if (log)
            {
                Debug.Log($"[SAMの絵] {count} 枚を割り当てました。");
                if (unknown.Count > 0)
                    Debug.LogWarning("[SAMの絵] 名前から場所がわからない画像があります(例: valence_1, arousal_4, dot, select, select_dot, valence_select):\n" +
                                     string.Join("\n", unknown));
            }
            return count;
        }

        private static SamAxis ParseAxis(string s)
        {
            switch (s.ToLowerInvariant())
            {
                case "valence": return SamAxis.Valence;
                case "arousal": return SamAxis.Arousal;
                default: return SamAxis.Dominance;
            }
        }
    }

    /// <summary>
    /// Art フォルダに入れた画像を UI 用の設定(Sprite・ミップマップなし)で読み込み、
    /// Art/SAM の画像が増えたら自動で割り当て直す。
    /// </summary>
    internal sealed class SamArtPostprocessor : AssetPostprocessor
    {
        /// <summary>BGM は大きいので、少しずつ読みながら鳴らす設定にする(初回だけ)。</summary>
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(BgmAssigner.AudioDir + "/")) return;
            var ai = (AudioImporter)assetImporter;
            if (!ai.importSettingsMissing) return;
            var s = ai.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            ai.defaultSampleSettings = s;
            ai.loadInBackground = true;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SamArtAssigner.ArtDir + "/")) return;
            var ti = (TextureImporter)assetImporter;
            if (!ti.importSettingsMissing) return; // 2回目以降は手で変えた設定を優先する
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            // 取り込みが終わった直後にその場で割り当てる(念のため、少し後にもう一度割り当てる)
            Run(imported, moved, SamArtAssigner.SamDir, () => SamArtAssigner.Assign(true));
            Run(imported, moved, NaviArtAssigner.NaviDir, () => NaviArtAssigner.Assign(true));
            Run(imported, moved, UiArtAssigner.UiDir, () => UiArtAssigner.Assign(true));
            Run(imported, moved, UiArtAssigner.FontDir, () => UiArtAssigner.Assign(true));
            Run(imported, moved, BgmAssigner.AudioDir, () => BgmAssigner.Assign(true));
        }

        private static void Run(string[] imported, string[] moved, string dir, System.Func<int> assign)
        {
            if (!Touches(imported, dir) && !Touches(moved, dir)) return;
            try { assign(); }
            catch (System.Exception e) { Debug.LogWarning("[絵の割り当て] 取り込み中の割り当てに失敗しました。少し後にやり直します: " + e.Message); }
            EditorApplication.delayCall += () => assign();
        }

        private static bool Touches(string[] paths, string dir)
        {
            foreach (var p in paths)
                if (p.StartsWith(dir + "/")) return true;
            return false;
        }
    }
}
