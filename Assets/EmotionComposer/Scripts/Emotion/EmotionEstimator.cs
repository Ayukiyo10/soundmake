using System.Collections.Generic;

namespace EmotionComposer.Emotion
{
    /// <summary>
    /// 回答から感情(V/A/D と確信度)を推定する純C#クラス(UnityEngine非依存)。
    /// 1問ごとに AddAnswer を呼ぶと、途中経過の Current / CurrentLabel / Seed が更新される。
    /// </summary>
    public sealed class EmotionEstimator
    {
        private readonly List<AnswerRecord> _answers = new List<AnswerRecord>(16);
        private readonly List<double> _work = new List<double>(16);
        private readonly EstimatorSettings _settings;

        /// <summary>回答済みのリスト(読み取り専用)</summary>
        public IReadOnlyList<AnswerRecord> Answers => _answers;

        /// <summary>現在の推定結果</summary>
        public EmotionState Current { get; private set; }

        /// <summary>現在の感情ラベル</summary>
        public EmotionLabel CurrentLabel { get; private set; }

        /// <summary>現在の基準時間(秒)。回答が無ければ0。</summary>
        public double BaselineSeconds { get; private set; }

        /// <summary>回答から決まるシード(回答値と回答時間がミリ秒まで同じなら同じ値)</summary>
        public ulong Seed { get; private set; }

        public EstimatorSettings Settings => _settings;

        public EmotionEstimator() : this(new EstimatorSettings()) { }

        public EmotionEstimator(EstimatorSettings settings)
        {
            _settings = settings ?? new EstimatorSettings();
            Reset();
        }

        /// <summary>最初からやり直す。</summary>
        public void Reset()
        {
            _answers.Clear();
            Recalculate();
        }

        /// <summary>回答を1件追加し、推定結果を更新して返す。</summary>
        public EmotionState AddAnswer(AnswerRecord record)
        {
            _answers.Add(record);
            Recalculate();
            return Current;
        }

        private void Recalculate()
        {
            float sumV = 0f, sumA = 0f, sumD = 0f;
            int nV = 0, nA = 0, nD = 0;
            for (int i = 0; i < _answers.Count; i++)
            {
                var r = _answers[i];
                switch (r.Axis)
                {
                    case SamAxis.Valence: sumV += r.Normalized; nV++; break;
                    case SamAxis.Arousal: sumA += r.Normalized; nA++; break;
                    default: sumD += r.Normalized; nD++; break;
                }
            }

            BaselineSeconds = ConfidenceCalculator.BaselineSeconds(_answers, _settings, _work);
            float confidence = ConfidenceCalculator.Overall(_answers, _settings, _work);

            Current = new EmotionState(
                nV > 0 ? sumV / nV : 0f,
                nA > 0 ? sumA / nA : 0f,
                nD > 0 ? sumD / nD : 0f,
                confidence,
                _answers.Count, nV, nA, nD);
            CurrentLabel = EmotionLabeler.Classify(Current, _settings);
            Seed = AnswerSeed.Compute(_answers);
        }
    }
}
