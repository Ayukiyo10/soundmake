namespace EmotionComposer.Emotion
{
    /// <summary>1問ぶんの回答記録。</summary>
    public readonly struct AnswerRecord
    {
        /// <summary>何問目か(0始まり)</summary>
        public readonly int QuestionIndex;
        /// <summary>回答した軸</summary>
        public readonly SamAxis Axis;
        /// <summary>回答値(1〜9)</summary>
        public readonly int Value;
        /// <summary>質問表示から決定までの秒数</summary>
        public readonly double Seconds;

        public AnswerRecord(int questionIndex, SamAxis axis, int value, double seconds)
        {
            QuestionIndex = questionIndex;
            Axis = axis;
            Value = value;
            Seconds = seconds;
        }

        /// <summary>回答値を -1〜+1 に正規化した値。</summary>
        public float Normalized => EmotionMath.NormalizeAnswer(Value);
    }
}
