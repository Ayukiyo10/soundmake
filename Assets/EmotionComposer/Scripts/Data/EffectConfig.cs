using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>輪と粒の色の決め方</summary>
    public enum EffectColorMode
    {
        [InspectorName("気持ちの色(快さ→色合い、高ぶり→鮮やかさ)")] Mood,
        [InspectorName("答えの色(進捗バーと同じ)")] AnswerColor,
        [InspectorName("固定の色")] Fixed,
    }

    /// <summary>
    /// 選択・決定時の演出と背景の調整値。
    /// Vector2 は (最小, 最大) で、回答値(または推定値)に応じてその間を補間する。
    /// ・Valence → 色相(寒色⇔暖色)
    /// ・Arousal → 粒の数・速さ・画面のゆれ・彩度
    /// ・Dominance → 粒や波紋の大きさと重さ
    /// </summary>
    [CreateAssetMenu(fileName = "EffectConfig", menuName = "EmotionComposer/Effect Config")]
    public sealed class EffectConfig : ScriptableObject
    {
        [Header("色(Valence → 色相、Arousal → 彩度)")]
        [Range(0f, 1f)] public float coolHue = 0.58f;
        [Range(0f, 1f)] public float warmHue = 0.07f;
        public Vector2 saturation = new Vector2(0.35f, 0.85f);
        [Range(0f, 1f)] public float brightness = 1f;

        [Header("選んだとき・決定したときの、輪と粒の色")]
        [Tooltip("輪(波紋)の色の決め方")]
        public EffectColorMode rippleColorMode = EffectColorMode.Mood;
        [Tooltip("輪の色(「固定の色」のとき)")]
        public Color rippleColor = new Color(1f, 0.75f, 0.4f, 1f);
        [Tooltip("粒の色の決め方")]
        public EffectColorMode particleColorMode = EffectColorMode.Mood;
        [Tooltip("粒の色(「固定の色」のとき)")]
        public Color particleColor = new Color(1f, 0.85f, 0.6f, 1f);
        [Tooltip("粒の色を白に寄せてばらつかせる量(0 でばらつかない)")]
        [Range(0f, 1f)] public float particleWhiteMix = 0.35f;

        [Header("粒(Arousal → 数・速さ、Dominance → 大きさ・重さ)")]
        public Vector2 selectParticleCount = new Vector2(4, 14);
        public Vector2 confirmParticleCount = new Vector2(16, 56);
        [Tooltip("粒の速さ(ワールド単位/秒)")]
        public Vector2 particleSpeed = new Vector2(1.2f, 5.5f);
        [Tooltip("粒の大きさ(ワールド単位)")]
        public Vector2 particleSize = new Vector2(0.06f, 0.24f);
        [Tooltip("重さ(負=ふわっと上へ、正=ずしっと落ちる)")]
        public Vector2 particleGravity = new Vector2(-0.15f, 0.6f);
        [Tooltip("粒の寿命(秒)")]
        public Vector2 particleLifetime = new Vector2(0.5f, 1.1f);
        [Tooltip("決定時は粒を大きくする倍率")]
        public float confirmSizeScale = 1.3f;

        [Header("波紋(Dominance → 大きさ・太さ)")]
        [Tooltip("広がる半径(px)")]
        public Vector2 rippleRadius = new Vector2(110f, 320f);
        [Tooltip("輪の太さ(px)")]
        public Vector2 rippleThickness = new Vector2(3f, 10f);
        public float selectRippleDuration = 0.45f;
        public float confirmRippleDuration = 0.75f;
        [Range(0f, 1f)] public float selectRippleAlpha = 0.35f;
        [Range(0f, 1f)] public float confirmRippleAlpha = 0.85f;
        [Tooltip("決定時の波紋の大きさの倍率")]
        public float confirmRippleScale = 1.35f;

        [Header("画面のゆれ(Arousal → 強さ)")]
        [Tooltip("決定時のゆれ幅(px)")]
        public Vector2 shakeAmplitude = new Vector2(0f, 22f);
        [Tooltip("選択時は決定時の何倍か")]
        [Range(0f, 1f)] public float selectShakeScale = 0.12f;
        public float shakeDuration = 0.3f;
        public float shakeFrequency = 28f;

        [Header("効果音(今の曲のキーとスケールの音で鳴らす)")]
        [Range(0f, 1f)] public float selectSfxVelocity = 0.4f;
        public Vector2 confirmSfxVelocity = new Vector2(0.6f, 1f);
        [Tooltip("決定時の分散和音の音の間隔(秒)")]
        public float confirmArpSpacing = 0.07f;
        public int confirmArpNotes = 3;

        [Header("背景(推定中の感情でゆっくり変わる)")]
        public Color warmTop = new Color(0.30f, 0.16f, 0.22f);
        public Color warmBottom = new Color(0.12f, 0.06f, 0.09f);
        public Color coolTop = new Color(0.08f, 0.14f, 0.30f);
        public Color coolBottom = new Color(0.03f, 0.05f, 0.12f);
        [Tooltip("Valence による色の変化の強さ")]
        [Range(0f, 1f)] public float backgroundStrength = 0.8f;
        [Tooltip("Arousal による明るさ(低い, 高い)")]
        public Vector2 backgroundBrightness = new Vector2(0.75f, 1.3f);
        [Tooltip("Dominance が低いほど暗く沈ませる量")]
        [Range(0f, 1f)] public float backgroundDominanceDepth = 0.25f;
        [Tooltip("背景色の追従速度(小さいほどゆっくり)")]
        public float backgroundLerpSpeed = 0.6f;

        public static float Lerp(Vector2 range, float t01) => Mathf.Lerp(range.x, range.y, Mathf.Clamp01(t01));

        /// <summary>Valence(-1〜1)と Arousal(-1〜1)から演出の色を作る</summary>
        public Color MoodColor(float valence, float arousal, float alpha = 1f)
        {
            // 寒色→紫→暖色 と回る(緑を通らないように、暖色側を1周ぶん先に置く)
            float warm = warmHue < coolHue ? warmHue + 1f : warmHue;
            float hue = Mathf.Repeat(Mathf.Lerp(coolHue, warm, (valence + 1f) * 0.5f), 1f);
            float sat = Lerp(saturation, (arousal + 1f) * 0.5f);
            var c = Color.HSVToRGB(hue, sat, brightness);
            c.a = alpha;
            return c;
        }
    }
}
