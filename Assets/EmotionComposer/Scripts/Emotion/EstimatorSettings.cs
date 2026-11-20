using System;

namespace EmotionComposer.Emotion
{
    /// <summary>
    /// 感情推定の調整値。EmotionConfig(ScriptableObject)からInspectorで編集する。
    /// </summary>
    [Serializable]
    public sealed class EstimatorSettings
    {
        // ---- 回答時間と確信度 ----

        /// <summary>基準時間に使う最初の問題数(この問題数ぶんの回答時間の中央値)</summary>
        public int baselineQuestionCount = 3;

        /// <summary>回答時間として扱う最短秒数(誤クリックなどで極端に短い値を丸める)</summary>
        public double minSeconds = 0.3;

        /// <summary>回答時間として扱う最長秒数(放置などで極端に長い値を丸める)</summary>
        public double maxSeconds = 60.0;

        /// <summary>基準時間ちょうどで答えたときの確信度</summary>
        public float confidenceAtBaseline = 0.6f;

        /// <summary>回答時間が2倍になるごとに下がる確信度(半分になるごとに上がる)</summary>
        public float confidencePerDoubling = 0.3f;

        /// <summary>まだ回答がないときの確信度</summary>
        public float defaultConfidence = 0.5f;

        // ---- ラベル分類 ----

        /// <summary>V-A平面で原点からこの距離未満なら「ニュートラル」</summary>
        public float neutralRadius = 0.25f;

        /// <summary>D がこの値以上なら「力強い」、-この値以下なら「頼りない(そっと)」</summary>
        public float dominanceThreshold = 0.3f;
    }
}
