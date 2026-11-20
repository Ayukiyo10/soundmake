namespace EmotionComposer.Emotion
{
    /// <summary>ある時点での感情推定結果(途中経過も含む)。</summary>
    public readonly struct EmotionState
    {
        /// <summary>快-不快 (-1〜+1)</summary>
        public readonly float Valence;
        /// <summary>覚醒-沈静 (-1〜+1)</summary>
        public readonly float Arousal;
        /// <summary>支配-被支配 (-1〜+1)</summary>
        public readonly float Dominance;
        /// <summary>確信度 (0〜1)。回答時間から算出。</summary>
        public readonly float Confidence;
        /// <summary>回答済みの問題数</summary>
        public readonly int AnswerCount;
        /// <summary>軸ごとの回答数(V,A,D)</summary>
        public readonly int ValenceCount, ArousalCount, DominanceCount;

        public EmotionState(float valence, float arousal, float dominance, float confidence,
            int answerCount, int valenceCount, int arousalCount, int dominanceCount)
        {
            Valence = valence;
            Arousal = arousal;
            Dominance = dominance;
            Confidence = confidence;
            AnswerCount = answerCount;
            ValenceCount = valenceCount;
            ArousalCount = arousalCount;
            DominanceCount = dominanceCount;
        }

        /// <summary>何も回答していない初期状態。</summary>
        public static EmotionState Neutral(float defaultConfidence) =>
            new EmotionState(0f, 0f, 0f, defaultConfidence, 0, 0, 0, 0);

        /// <summary>軸の値を取得する。</summary>
        public float Get(SamAxis axis)
        {
            switch (axis)
            {
                case SamAxis.Valence: return Valence;
                case SamAxis.Arousal: return Arousal;
                default: return Dominance;
            }
        }

        /// <summary>その軸に1つ以上回答があるか。</summary>
        public bool HasAxis(SamAxis axis)
        {
            switch (axis)
            {
                case SamAxis.Valence: return ValenceCount > 0;
                case SamAxis.Arousal: return ArousalCount > 0;
                default: return DominanceCount > 0;
            }
        }

        public override string ToString() =>
            $"V={Valence:+0.00;-0.00} A={Arousal:+0.00;-0.00} D={Dominance:+0.00;-0.00} C={Confidence:0.00} n={AnswerCount}";
    }
}
