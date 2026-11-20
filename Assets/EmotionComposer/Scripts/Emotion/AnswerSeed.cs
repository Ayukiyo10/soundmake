using System;
using System.Collections.Generic;

namespace EmotionComposer.Emotion
{
    /// <summary>
    /// 回答から作曲用のシードを作る。
    /// 仕様:回答値と回答時間(ミリ秒単位)が完全に同じときだけ同じシードになる。
    /// FNV-1a(64bit)で計算するので、実行環境が変わっても同じ値になる。
    /// </summary>
    public static class AnswerSeed
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static ulong Compute(IReadOnlyList<AnswerRecord> answers) => Compute(answers, answers.Count);

        /// <summary>先頭から count 件だけを使ってシードを作る</summary>
        public static ulong Compute(IReadOnlyList<AnswerRecord> answers, int count)
        {
            ulong h = OffsetBasis;
            int n = Math.Min(count, answers.Count);
            for (int i = 0; i < n; i++)
            {
                var a = answers[i];
                h = Mix(h, (ulong)(int)a.Axis);
                h = Mix(h, (ulong)a.Value);
                h = Mix(h, (ulong)ToMilliseconds(a.Seconds));
            }
            return h;
        }

        /// <summary>秒をミリ秒(整数)に丸める。比較の単位をここで決めている。</summary>
        public static long ToMilliseconds(double seconds) => (long)Math.Round(Math.Max(0.0, seconds) * 1000.0);

        private static ulong Mix(ulong h, ulong value)
        {
            // 8バイトを1バイトずつ混ぜる
            for (int b = 0; b < 8; b++)
            {
                h ^= (value >> (b * 8)) & 0xFF;
                h *= Prime;
            }
            return h;
        }
    }
}
