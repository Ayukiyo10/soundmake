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
    /// </summary>
    internal sealed class BuildPostprocess : IPostprocessBuildWithReport
    {
        private const string BatSource = "Assets/EmotionComposer/Tools~/allow_song_share.bat";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows && target != BuildTarget.StandaloneWindows64) return;
            if (!File.Exists(BatSource)) return;
            string dir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(dir)) return;
            File.Copy(BatSource, Path.Combine(dir, Path.GetFileName(BatSource)), true);
            Debug.Log("[Build] スマホ受け渡し用の設定ファイルを置きました: " + Path.Combine(dir, Path.GetFileName(BatSource)));
        }
    }
}
