using System.Collections.Generic;
using EmotionComposer.Emotion;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    /// <summary>EmotionEstimator(V/A/D の平均と途中経過)のテスト。</summary>
    public class EmotionEstimatorTests
    {
        private const float Eps = 1e-4f;

        private static AnswerRecord A(int index, SamAxis axis, int value, double seconds = 2.0) =>
            new AnswerRecord(index, axis, value, seconds);

        [TestCase(1, -1f)]
        [TestCase(3, -0.5f)]
        [TestCase(5, 0f)]
        [TestCase(7, 0.5f)]
        [TestCase(9, 1f)]
        public void 回答値は_マイナス1からプラス1に正規化される(int value, float expected)
        {
            Assert.AreEqual(expected, EmotionMath.NormalizeAnswer(value), Eps);
        }

        [TestCase(0, -1f)]
        [TestCase(12, 1f)]
        public void 範囲外の回答値は端に丸められる(int value, float expected)
        {
            Assert.AreEqual(expected, EmotionMath.NormalizeAnswer(value), Eps);
        }

        [Test]
        public void 初期状態は全軸0で回答なし()
        {
            var e = new EmotionEstimator();
            Assert.AreEqual(0, e.Current.AnswerCount);
            Assert.AreEqual(0f, e.Current.Valence, Eps);
            Assert.AreEqual(0f, e.Current.Arousal, Eps);
            Assert.AreEqual(0f, e.Current.Dominance, Eps);
            Assert.IsFalse(e.Current.HasAxis(SamAxis.Valence));
            Assert.AreEqual(e.Settings.defaultConfidence, e.Current.Confidence, Eps);
        }

        [Test]
        public void 軸ごとに平均して正規化する()
        {
            var e = new EmotionEstimator();
            // V: 9,5,7 → 1, 0, 0.5 → 平均0.5
            // A: 7,1,3 → 0.5,-1,-0.5 → 平均-1/3
            // D: 3,9,9 → -0.5,1,1 → 平均0.5
            int[] values = { 9, 7, 3, 5, 1, 9, 7, 3, 9 };
            for (int i = 0; i < values.Length; i++)
            {
                e.AddAnswer(A(i, (SamAxis)(i % 3), values[i]));
            }
            Assert.AreEqual(0.5f, e.Current.Valence, Eps);
            Assert.AreEqual(-1f / 3f, e.Current.Arousal, Eps);
            Assert.AreEqual(0.5f, e.Current.Dominance, Eps);
            Assert.AreEqual(9, e.Current.AnswerCount);
            Assert.AreEqual(3, e.Current.ValenceCount);
        }

        [Test]
        public void 一問ごとに途中経過が更新される()
        {
            var e = new EmotionEstimator();

            var s1 = e.AddAnswer(A(0, SamAxis.Valence, 9));
            Assert.AreEqual(1f, s1.Valence, Eps);
            Assert.IsTrue(s1.HasAxis(SamAxis.Valence));
            Assert.IsFalse(s1.HasAxis(SamAxis.Arousal), "まだ答えていない軸は未回答のまま");
            Assert.AreEqual(0f, s1.Arousal, Eps, "未回答の軸は0(中央)");

            var s2 = e.AddAnswer(A(1, SamAxis.Arousal, 1));
            Assert.AreEqual(1f, s2.Valence, Eps);
            Assert.AreEqual(-1f, s2.Arousal, Eps);

            var s3 = e.AddAnswer(A(2, SamAxis.Valence, 5));
            Assert.AreEqual(0.5f, s3.Valence, Eps, "同じ軸の2回目で平均が変わる");
            Assert.AreEqual(3, s3.AnswerCount);
        }

        [Test]
        public void Resetで最初からやり直せる()
        {
            var e = new EmotionEstimator();
            e.AddAnswer(A(0, SamAxis.Valence, 9));
            e.AddAnswer(A(1, SamAxis.Arousal, 9));
            e.Reset();
            Assert.AreEqual(0, e.Answers.Count);
            Assert.AreEqual(0f, e.Current.Valence, Eps);
            Assert.AreEqual(0.0, e.BaselineSeconds, 1e-9);
        }

        [Test]
        public void 推定結果にラベルとシードが付く()
        {
            var e = new EmotionEstimator();
            e.AddAnswer(A(0, SamAxis.Valence, 9));
            e.AddAnswer(A(1, SamAxis.Arousal, 9));
            Assert.AreEqual(EmotionCategory.Excited, e.CurrentLabel.Category);
            Assert.AreNotEqual(0UL, e.Seed);
        }
    }

    /// <summary>回答時間からの確信度のテスト。</summary>
    public class ConfidenceTests
    {
        private const float Eps = 1e-4f;
        private readonly List<double> _work = new List<double>();

        private static List<AnswerRecord> Times(params double[] seconds)
        {
            var list = new List<AnswerRecord>();
            for (int i = 0; i < seconds.Length; i++) list.Add(new AnswerRecord(i, (SamAxis)(i % 3), 5, seconds[i]));
            return list;
        }

        [Test]
        public void 中央値_奇数個と偶数個()
        {
            Assert.AreEqual(3.0, ConfidenceCalculator.Median(new List<double> { 5, 1, 3 }), 1e-9);
            Assert.AreEqual(2.5, ConfidenceCalculator.Median(new List<double> { 4, 1, 3, 2 }), 1e-9);
            Assert.AreEqual(0.0, ConfidenceCalculator.Median(new List<double>()), 1e-9);
        }

        [Test]
        public void 基準時間は最初の3問の中央値()
        {
            var s = new EstimatorSettings();
            // 最初の3問 2,6,4 → 中央値4。4問目以降(100秒)は基準に入らない
            var answers = Times(2, 6, 4, 100, 100);
            Assert.AreEqual(4.0, ConfidenceCalculator.BaselineSeconds(answers, s, _work), 1e-9);
        }

        [Test]
        public void 基準時間は3問未満なら暫定値()
        {
            var s = new EstimatorSettings();
            Assert.AreEqual(0.0, ConfidenceCalculator.BaselineSeconds(Times(), s, _work), 1e-9);
            Assert.AreEqual(3.0, ConfidenceCalculator.BaselineSeconds(Times(3), s, _work), 1e-9);
            Assert.AreEqual(4.0, ConfidenceCalculator.BaselineSeconds(Times(2, 6), s, _work), 1e-9);
        }

        [Test]
        public void 基準と同じ時間なら基準の確信度()
        {
            var s = new EstimatorSettings();
            Assert.AreEqual(s.confidenceAtBaseline, ConfidenceCalculator.ForAnswer(4, 4, s), Eps);
        }

        [Test]
        public void 速いほど確信度が上がり_遅いほど下がる()
        {
            var s = new EstimatorSettings { confidenceAtBaseline = 0.6f, confidencePerDoubling = 0.3f };
            Assert.AreEqual(0.9f, ConfidenceCalculator.ForAnswer(2, 4, s), Eps, "半分の時間 → +0.3");
            Assert.AreEqual(0.3f, ConfidenceCalculator.ForAnswer(8, 4, s), Eps, "2倍の時間 → -0.3");
            Assert.AreEqual(0.0f, ConfidenceCalculator.ForAnswer(16, 4, s), Eps, "4倍の時間 → 0");
        }

        [Test]
        public void 確信度は0から1に収まる()
        {
            var s = new EstimatorSettings();
            Assert.AreEqual(1f, ConfidenceCalculator.ForAnswer(0.3, 10, s), Eps);
            Assert.AreEqual(0f, ConfidenceCalculator.ForAnswer(60, 1, s), Eps);
        }

        [Test]
        public void 極端な回答時間は丸められる()
        {
            var s = new EstimatorSettings { minSeconds = 0.3, maxSeconds = 60 };
            Assert.AreEqual(0.3, ConfidenceCalculator.ClampSeconds(0.01, s), 1e-9);
            Assert.AreEqual(60.0, ConfidenceCalculator.ClampSeconds(999, s), 1e-9);
            // 0秒でもエラーにならない
            Assert.DoesNotThrow(() => ConfidenceCalculator.ForAnswer(0, 0.3, s));
        }

        [Test]
        public void 全体の確信度は各問の平均で_基準が決まると過去の分も評価し直す()
        {
            var s = new EstimatorSettings { confidenceAtBaseline = 0.6f, confidencePerDoubling = 0.3f };
            var e = new EmotionEstimator(s);

            // 1問目だけ: 基準=自分自身 → 0.6
            e.AddAnswer(new AnswerRecord(0, SamAxis.Valence, 5, 2.0));
            Assert.AreEqual(0.6f, e.Current.Confidence, Eps);

            // 3問目まで: 2,4,8 → 基準4。各 0.9, 0.6, 0.3 → 平均0.6
            e.AddAnswer(new AnswerRecord(1, SamAxis.Arousal, 5, 4.0));
            e.AddAnswer(new AnswerRecord(2, SamAxis.Dominance, 5, 8.0));
            Assert.AreEqual(4.0, e.BaselineSeconds, 1e-9);
            Assert.AreEqual(0.6f, e.Current.Confidence, Eps);

            // 4問目を直感的に(1秒=基準の1/4 → 1.0)答えると全体が上がる
            e.AddAnswer(new AnswerRecord(3, SamAxis.Valence, 5, 1.0));
            Assert.AreEqual((0.9f + 0.6f + 0.3f + 1.0f) / 4f, e.Current.Confidence, Eps);
        }

        [Test]
        public void 迷った回答が続くと確信度が下がる()
        {
            var e = new EmotionEstimator();
            for (int i = 0; i < 3; i++) e.AddAnswer(new AnswerRecord(i, (SamAxis)(i % 3), 5, 2.0));
            float before = e.Current.Confidence;
            for (int i = 3; i < 9; i++) e.AddAnswer(new AnswerRecord(i, (SamAxis)(i % 3), 5, 10.0));
            Assert.Less(e.Current.Confidence, before);
        }
    }

    /// <summary>感情ラベル分類のテスト。</summary>
    public class EmotionLabelerTests
    {
        private static EmotionState S(float v, float a, float d) => new EmotionState(v, a, d, 0.5f, 9, 3, 3, 3);
        private readonly EstimatorSettings _s = new EstimatorSettings { neutralRadius = 0.25f, dominanceThreshold = 0.3f };

        [TestCase(0.6f, 0.6f, EmotionCategory.Excited)]
        [TestCase(0.6f, -0.6f, EmotionCategory.Calm)]
        [TestCase(-0.6f, 0.6f, EmotionCategory.Tense)]
        [TestCase(-0.6f, -0.6f, EmotionCategory.Melancholy)]
        [TestCase(0.1f, -0.1f, EmotionCategory.Neutral)]
        [TestCase(0f, 0f, EmotionCategory.Neutral)]
        public void 象限でカテゴリが決まる(float v, float a, EmotionCategory expected)
        {
            Assert.AreEqual(expected, EmotionLabeler.Classify(S(v, a, 0f), _s).Category);
        }

        [Test]
        public void ニュートラルの境界()
        {
            // 半径0.25ちょうどはニュートラルではない(未満のみニュートラル)
            Assert.AreEqual(EmotionCategory.Neutral, EmotionLabeler.CategoryOf(0.249f, 0f, 0.25f));
            Assert.AreNotEqual(EmotionCategory.Neutral, EmotionLabeler.CategoryOf(0.25f, 0f, 0.25f));
        }

        [TestCase(0.5f, DominanceTone.Strong)]
        [TestCase(0.3f, DominanceTone.Strong)]
        [TestCase(0.29f, DominanceTone.Normal)]
        [TestCase(-0.29f, DominanceTone.Normal)]
        [TestCase(-0.3f, DominanceTone.Gentle)]
        public void Dで味付けが決まる(float d, DominanceTone expected)
        {
            Assert.AreEqual(expected, EmotionLabeler.ToneOf(d, 0.3f));
        }

        [Test]
        public void 低V高AはDで怒りと不安に分かれる()
        {
            Assert.AreEqual("怒り・苛立ち", EmotionLabeler.Classify(S(-0.6f, 0.6f, 0.6f), _s).Name);
            Assert.AreEqual("不安・おびえ", EmotionLabeler.Classify(S(-0.6f, 0.6f, -0.6f), _s).Name);
            Assert.AreEqual("緊張", EmotionLabeler.Classify(S(-0.6f, 0.6f, 0f), _s).Name);
        }

        [Test]
        public void 他のカテゴリはDで修飾語が付く()
        {
            Assert.AreEqual("力強いワクワク・高揚", EmotionLabeler.Classify(S(0.6f, 0.6f, 0.6f), _s).Name);
            Assert.AreEqual("そっとした穏やか・安らぎ", EmotionLabeler.Classify(S(0.6f, -0.6f, -0.6f), _s).Name);
            Assert.AreEqual("憂うつ・物悲しさ", EmotionLabeler.Classify(S(-0.6f, -0.6f, 0f), _s).Name);
        }

        [Test]
        public void すべてのラベルに説明がある()
        {
            foreach (EmotionCategory c in System.Enum.GetValues(typeof(EmotionCategory)))
            foreach (DominanceTone t in System.Enum.GetValues(typeof(DominanceTone)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(EmotionLabeler.NameOf(c, t)));
                Assert.IsFalse(string.IsNullOrEmpty(EmotionLabeler.DescriptionOf(c, t)));
            }
        }
    }

    /// <summary>シード(同じ回答なら同じ曲)のテスト。</summary>
    public class AnswerSeedTests
    {
        private static List<AnswerRecord> Answers(int[] values, double[] seconds)
        {
            var list = new List<AnswerRecord>();
            for (int i = 0; i < values.Length; i++) list.Add(new AnswerRecord(i, (SamAxis)(i % 3), values[i], seconds[i]));
            return list;
        }

        private static readonly int[] V = { 9, 7, 3, 5, 1, 9, 7, 3, 9 };
        private static readonly double[] T = { 2.1, 3.4, 1.9, 2.2, 5.0, 1.1, 2.0, 2.7, 3.3 };

        [Test]
        public void 回答値と時間が完全に同じなら同じシード()
        {
            Assert.AreEqual(AnswerSeed.Compute(Answers(V, T)), AnswerSeed.Compute(Answers(V, T)));
        }

        [Test]
        public void ミリ秒未満の差は同じとみなす()
        {
            var t2 = (double[])T.Clone();
            t2[4] += 0.0004; // 0.4ms
            Assert.AreEqual(AnswerSeed.Compute(Answers(V, T)), AnswerSeed.Compute(Answers(V, t2)));
        }

        [Test]
        public void 回答時間が1ミリ秒違えば別のシード()
        {
            var t2 = (double[])T.Clone();
            t2[4] += 0.001;
            Assert.AreNotEqual(AnswerSeed.Compute(Answers(V, T)), AnswerSeed.Compute(Answers(V, t2)));
        }

        [Test]
        public void 回答値が1つ違えば別のシード()
        {
            var v2 = (int[])V.Clone();
            v2[8] = 8;
            Assert.AreNotEqual(AnswerSeed.Compute(Answers(V, T)), AnswerSeed.Compute(Answers(v2, T)));
        }

        [Test]
        public void 回答の順番が違えば別のシード()
        {
            var v2 = (int[])V.Clone();
            (v2[0], v2[3]) = (v2[3], v2[0]);
            Assert.AreNotEqual(AnswerSeed.Compute(Answers(V, T)), AnswerSeed.Compute(Answers(v2, T)));
        }
    }
}
