using System;
using System.Collections.Generic;
using EmotionComposer.Emotion;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 質問文と軸の表示情報を管理する ScriptableObject。
    /// Inspector から文を差し替えたり、問題を増減できる。
    /// </summary>
    [CreateAssetMenu(fileName = "QuestionDatabase", menuName = "EmotionComposer/Question Database")]
    public sealed class QuestionDatabase : ScriptableObject
    {
        [Serializable]
        public sealed class QuestionEntry
        {
            [Tooltip("この問題で答えるSAMの軸")]
            public SamAxis axis;
            [Tooltip("お題文")]
            [TextArea(2, 4)] public string text;
        }

        [Serializable]
        public sealed class AxisInfo
        {
            public SamAxis axis;
            [Tooltip("軸の表示名(例: 快さ)")]
            public string displayName;
            [Tooltip("回答値1側(左端)のラベル")]
            public string lowLabel;
            [Tooltip("回答値9側(右端)のラベル")]
            public string highLabel;
        }

        [SerializeField] private List<QuestionEntry> questions = new List<QuestionEntry>();
        [SerializeField] private List<AxisInfo> axes = new List<AxisInfo>();

        public int Count => questions.Count;

        public QuestionEntry Get(int index) => questions[index];

        public AxisInfo GetAxis(SamAxis axis)
        {
            for (int i = 0; i < axes.Count; i++)
            {
                if (axes[i].axis == axis) return axes[i];
            }
            return null;
        }

#if UNITY_EDITOR
        /// <summary>エディタのセットアップ用。既定の内容を書き込む。</summary>
        public void EditorSetContents(List<QuestionEntry> newQuestions, List<AxisInfo> newAxes)
        {
            questions = newQuestions;
            axes = newAxes;
        }
#endif
    }
}
