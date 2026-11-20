using System;

namespace EmotionComposer.Emotion
{
    /// <summary>感情推定で使う小さな数学ユーティリティ(UnityEngine非依存)。</summary>
    public static class EmotionMath
    {
        /// <summary>回答値の最小値</summary>
        public const int MinAnswer = 1;
        /// <summary>回答値の最大値</summary>
        public const int MaxAnswer = 9;
        /// <summary>回答値の中央</summary>
        public const float MidAnswer = (MinAnswer + MaxAnswer) * 0.5f;
        /// <summary>中央から端までの幅</summary>
        public const float HalfRange = (MaxAnswer - MinAnswer) * 0.5f;

        /// <summary>1〜9 の回答値を -1〜+1 に変換する。</summary>
        public static float NormalizeAnswer(int value)
        {
            int v = Math.Max(MinAnswer, Math.Min(MaxAnswer, value));
            return (v - MidAnswer) / HalfRange;
        }

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static double Clamp(double v, double min, double max) => v < min ? min : (v > max ? max : v);
    }
}
