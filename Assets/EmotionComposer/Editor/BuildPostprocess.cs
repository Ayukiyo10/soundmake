using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// ビルドのあと、展示用の補助ファイルを exe と同じフォルダに置く。
    /// ・allow_song_share.bat … スマホへの受け渡しのための Windows の設定(ファイアウォール)
    /// ・cloudflared.exe … インターネット経由でスマホに渡すための中継ソフト(トンネル)
    /// </summary>
    internal sealed class BuildPostprocess : IPostprocessBuildWithReport
    {
        private const string BatSource = "Assets/EmotionComposer/Tools~/allow_song_share.bat";
        private const string TunnelSource = "Assets/EmotionComposer/Tools~/cloudflared.exe";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows && target != BuildTarget.StandaloneWindows64) return;
            string dir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(dir)) return;
            foreach (string src in new[] { BatSource, TunnelSource })
            {
                if (!File.Exists(src))
                {
                    Debug.LogWarning("[Build] 見つからないのでコピーしませんでした: " + src);
                    continue;
                }
                string dst = Path.Combine(dir, Path.GetFileName(src));
                File.Copy(src, dst, true);
                Debug.Log("[Build] スマホ受け渡し用のファイルを置きました: " + dst);
            }
        }
    }
}
