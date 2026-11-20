using System;

namespace EmotionComposer.Emotion
{
    /// <summary>V-A平面での大まかな感情の分類。</summary>
    public enum EmotionCategory
    {
        /// <summary>中央付近</summary>
        Neutral = 0,
        /// <summary>高V・高A:ワクワク・高揚</summary>
        Excited = 1,
        /// <summary>高V・低A:穏やか・安らぎ</summary>
        Calm = 2,
        /// <summary>低V・高A:不安・怒り・緊張</summary>
        Tense = 3,
        /// <summary>低V・低A:憂うつ・物悲しさ</summary>
        Melancholy = 4,
    }

    /// <summary>Dominance による味付け。</summary>
    public enum DominanceTone
    {
        /// <summary>頼りない・そっと</summary>
        Gentle = -1,
        Normal = 0,
        /// <summary>力強い</summary>
        Strong = 1,
    }

    /// <summary>分類結果。</summary>
    public readonly struct EmotionLabel
    {
        public readonly EmotionCategory Category;
        public readonly DominanceTone Tone;
        /// <summary>表示用の名前(例: 力強い高揚)</summary>
        public readonly string Name;
        /// <summary>短い説明</summary>
        public readonly string Description;

        public EmotionLabel(EmotionCategory category, DominanceTone tone, string name, string description)
        {
            Category = category;
            Tone = tone;
            Name = name;
            Description = description;
        }

        public override string ToString() => $"{Category}/{Tone} {Name}";
    }

    /// <summary>
    /// V/A/D から感情ラベルを決める。
    /// V-A平面の象限でカテゴリを決め、D で「力強い/そっと」の味付けをする。
    /// ※現在の仕様ではプレイヤーには見せず、作曲の素材選びと開発時の確認に使う。
    /// </summary>
    public static class EmotionLabeler
    {
        public static EmotionLabel Classify(EmotionState s, EstimatorSettings settings)
        {
            var category = CategoryOf(s.Valence, s.Arousal, settings.neutralRadius);
            var tone = ToneOf(s.Dominance, settings.dominanceThreshold);
            return new EmotionLabel(category, tone, NameOf(category, tone), DescriptionOf(category, tone));
        }

        public static EmotionCategory CategoryOf(float v, float a, float neutralRadius)
        {
            if (v * v + a * a < neutralRadius * neutralRadius) return EmotionCategory.Neutral;
            // 境界(ちょうど0)は明るい側・高い側に寄せる
            bool highV = v >= 0f;
            bool highA = a >= 0f;
            if (highV) return highA ? EmotionCategory.Excited : EmotionCategory.Calm;
            return highA ? EmotionCategory.Tense : EmotionCategory.Melancholy;
        }

        public static DominanceTone ToneOf(float d, float threshold)
        {
            if (d >= threshold) return DominanceTone.Strong;
            if (d <= -threshold) return DominanceTone.Gentle;
            return DominanceTone.Normal;
        }

        public static string NameOf(EmotionCategory c, DominanceTone t)
        {
            string baseName;
            switch (c)
            {
                case EmotionCategory.Excited: baseName = "ワクワク・高揚"; break;
                case EmotionCategory.Calm: baseName = "穏やか・安らぎ"; break;
                case EmotionCategory.Tense:
                    // 低V高Aは D で中身が変わる(支配的=怒り、被支配的=不安)
                    baseName = t == DominanceTone.Strong ? "怒り・苛立ち"
                        : t == DominanceTone.Gentle ? "不安・おびえ" : "緊張";
                    break;
                case EmotionCategory.Melancholy: baseName = "憂うつ・物悲しさ"; break;
                default: baseName = "ニュートラル"; break;
            }
            if (c == EmotionCategory.Tense) return baseName;
            switch (t)
            {
                case DominanceTone.Strong: return "力強い" + baseName;
                case DominanceTone.Gentle: return "そっとした" + baseName;
                default: return baseName;
            }
        }

        public static string DescriptionOf(EmotionCategory c, DominanceTone t)
        {
            switch (c)
            {
                case EmotionCategory.Excited: return "気持ちが明るく、エネルギーに満ちている状態です。";
                case EmotionCategory.Calm: return "満たされていて、ゆったりと落ち着いた状態です。";
                case EmotionCategory.Tense:
                    return t == DominanceTone.Strong
                        ? "思うようにいかないことに、力がこもっている状態です。"
                        : "心がざわついて、落ち着かない状態です。";
                case EmotionCategory.Melancholy: return "少し沈んで、静かに物思いにふけっている状態です。";
                default: return "大きくどちらにも傾いていない、フラットな状態です。";
            }
        }
    }
}
