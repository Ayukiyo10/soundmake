using EmotionComposer.Emotion;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>感情推定の調整値(Inspectorで編集)。</summary>
    [CreateAssetMenu(fileName = "EmotionConfig", menuName = "EmotionComposer/Emotion Config")]
    public sealed class EmotionConfig : ScriptableObject
    {
        [Tooltip("回答時間の評価やラベル分類のしきい値")]
        public EstimatorSettings settings = new EstimatorSettings();

        [Tooltip("1問答えるたびに推定結果をコンソールに出す(開発用。エディタと Development Build のときだけ)")]
        public bool logEachAnswer = true;
    }
}
