using System;
using System.Collections.Generic;

namespace EmotionComposer.Emotion
{
    /// <summary>
    /// 回答時間から確信度(0〜1)を求める。
    /// 最初の数問の回答時間の中央値をプレイヤー自身の「基準時間」とし、
    /// 基準より極端に長い=迷い(確信度↓)、極端に短い=直感的(確信度↑)と評価する。
    /// </summary>
    public static class ConfidenceCalculator
    {
        /// <summary>回答時間を設定の範囲に丸める。</summary>
        public static double ClampSeconds(double seconds, EstimatorSettings s) =>
            EmotionMath.Clamp(seconds, s.minSeconds, s.maxSeconds);

        /// <summary>
        /// 基準時間を求める。最初の baselineQuestionCount 問の中央値。
        /// 回答がまだその数に達していなければ、ある分だけで暫定の中央値を出す。
        /// 回答が無ければ 0 を返す。
        /// </summary>
        public static double BaselineSeconds(IReadOnlyList<AnswerRecord> answers, EstimatorSettings s, List<double> work)
        {
            int n = Math.Min(answers.Count, Math.Max(1, s.baselineQuestionCount));
            if (n == 0) return 0.0;
            work.Clear();
            for (int i = 0; i < n; i++) work.Add(ClampSeconds(answers[i].Seconds, s));
            return Median(work);
        }

        /// <summary>1問ぶんの確信度。基準と同じ時間なら confidenceAtBaseline。</summary>
        public static float ForAnswer(double seconds, double baseline, EstimatorSettings s)
        {
            if (baseline <= 0.0) return s.defaultConfidence;
            double t = ClampSeconds(seconds, s);
            double ratio = t / baseline;
            double c = s.confidenceAtBaseline - s.confidencePerDoubling * Math.Log(ratio, 2.0);
            return EmotionMath.Clamp01((float)c);
        }

        /// <summary>全回答の確信度の平均。基準時間が変わると過去の回答も評価し直す。</summary>
        public static float Overall(IReadOnlyList<AnswerRecord> answers, EstimatorSettings s, List<double> work)
        {
            if (answers.Count == 0) return s.defaultConfidence;
            double baseline = BaselineSeconds(answers, s, work);
            float sum = 0f;
            for (int i = 0; i < answers.Count; i++) sum += ForAnswer(answers[i].Seconds, baseline, s);
            return sum / answers.Count;
        }

        /// <summary>中央値(values は並べ替えられる)</summary>
        public static double Median(List<double> values)
        {
            if (values.Count == 0) return 0.0;
            values.Sort();
            int mid = values.Count / 2;
            return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) * 0.5;
        }
    }
}
