using System.Collections.Generic;
using EmotionComposer.Data;
using EmotionComposer.Emotion;

namespace EmotionComposer.EditorTools
{
    /// <summary>質問データの初期値(ダミー)。アセット作成時に一度だけ書き込む。</summary>
    internal static class DefaultContent
    {
        public static List<QuestionDatabase.QuestionEntry> Questions() => new List<QuestionDatabase.QuestionEntry>
        {
            Q(SamAxis.Valence,   "今日一日をふり返ると、どんな気持ちになりますか？"),
            Q(SamAxis.Arousal,   "いま、心と体はどれくらい高ぶっていますか？"),
            Q(SamAxis.Dominance, "いまの自分の状況を、自分でコントロールできていると感じますか？"),
            Q(SamAxis.Valence,   "最近よく思い出す出来事は、どんな気持ちを呼び起こしますか？"),
            Q(SamAxis.Arousal,   "明日の予定を思い浮かべると、胸の高鳴りはどれくらいですか？"),
            Q(SamAxis.Dominance, "誰かと話しているとき、自分はどれくらい主導権を持てていますか？"),
            Q(SamAxis.Valence,   "お気に入りの場所にいる自分を想像してください。どんな気分ですか？"),
            Q(SamAxis.Arousal,   "この画面を見ているいま、心の中のエネルギーはどれくらいですか？"),
            Q(SamAxis.Dominance, "これからの自分に、どれくらい自信がありますか？"),
        };

        public static List<QuestionDatabase.AxisInfo> Axes() => new List<QuestionDatabase.AxisInfo>
        {
            new QuestionDatabase.AxisInfo { axis = SamAxis.Valence,   displayName = "快さ",   lowLabel = "不快",           highLabel = "快" },
            new QuestionDatabase.AxisInfo { axis = SamAxis.Arousal,   displayName = "高ぶり", lowLabel = "落ち着いている", highLabel = "高ぶっている" },
            new QuestionDatabase.AxisInfo { axis = SamAxis.Dominance, displayName = "主導感", lowLabel = "圧倒されている", highLabel = "主導している" },
        };

        private static QuestionDatabase.QuestionEntry Q(SamAxis axis, string text) =>
            new QuestionDatabase.QuestionEntry { axis = axis, text = text };
    }
}
