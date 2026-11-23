using System;
using System.Collections.Generic;

namespace EmotionComposer.Music.Composition
{
    /// <summary>
    /// 会話(質問の前の説明)の読み方から、せっかち〜じっくりを 0〜1 で表し、曲のキー(主音)を選ぶ。UnityEngine非依存。
    /// ・1画面ごとに「次へ進むまでの時間 ÷ 読むのにかかる目安の時間」を求め、その中央値を使う
    ///   (目安の時間 = 文字数 ÷ readingCharsPerSecond。1回だけ長く放置した、などに引っぱられないよう中央値)
    /// ・目安の readingFastRatio 倍以下で進める人を 0(せっかち)、readingSlowRatio 倍以上かける人を 1(じっくり)とし、
    ///   その間は対数で割り振る(半分と2倍が同じだけ離れて感じられるように)
    /// ・スキップを押した人は、それまでの読み方と比べて速いほう(最大でも 0.25)にする
    /// </summary>
    public static class ReadingPace
    {
        public const float Unknown = -1f;
        private const float MinExpectedSeconds = 1f;
        private const float MinRatio = 0.05f;
        private const float MaxRatio = 8f;
        private const float SkippedMax = 0.25f;

        /// <param name="seconds">1画面ごとの、表示されてから次へ進むまでの秒数</param>
        /// <param name="chars">1画面ごとの文字数</param>
        /// <param name="skipped">スキップボタンで飛ばしたか</param>
        /// <returns>0(せっかち)〜1(じっくり)。何も測れなかったときは Unknown(-1)</returns>
        public static float Score(IReadOnlyList<float> seconds, IReadOnlyList<int> chars, bool skipped, ComposerSettings cfg)
        {
            cfg ??= new ComposerSettings();
            int n = Math.Min(seconds?.Count ?? 0, chars?.Count ?? 0);
            if (n == 0) return skipped ? 0f : Unknown;

            var ratios = new List<float>(n);
            float cps = Math.Max(1f, cfg.readingCharsPerSecond);
            for (int i = 0; i < n; i++)
            {
                float expected = Math.Max(MinExpectedSeconds, chars[i] / cps);
                float r = seconds[i] / expected;
                ratios.Add(Math.Min(MaxRatio, Math.Max(MinRatio, r)));
            }
            ratios.Sort();
            float median = n % 2 == 1 ? ratios[n / 2] : (ratios[n / 2 - 1] + ratios[n / 2]) * 0.5f;

            float lo = (float)Math.Log(Math.Max(MinRatio, cfg.readingFastRatio));
            float hi = (float)Math.Log(Math.Max(cfg.readingFastRatio + 0.01f, cfg.readingSlowRatio));
            float t = ((float)Math.Log(median) - lo) / (hi - lo);
            float score = Math.Min(1f, Math.Max(0f, t));

            if (skipped) score = n >= 2 ? Math.Min(score, SkippedMax) : 0f;
            return score;
        }

        /// <summary>読み方(0〜1)から主音の MIDI 番号を選ぶ。使わない設定・測れなかったときは -1(従来どおり最初の回答で決める)</summary>
        public static int KeyFor(float score, ComposerSettings cfg)
        {
            cfg ??= new ComposerSettings();
            if (!cfg.keyFromReading || score < 0f) return -1;
            var roots = cfg.readingKeyRoots;
            if (roots == null || roots.Length == 0) return -1;
            int i = (int)Math.Round(Math.Min(1f, score) * (roots.Length - 1));
            return roots[Math.Max(0, Math.Min(roots.Length - 1, i))];
        }
    }
}
