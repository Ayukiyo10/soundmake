using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 背景グラデーション。推定中の感情に応じて、少しずつ色が変わる。
    /// ・Valence  → 暖色(快)/寒色(不快)へ寄せる
    /// ・Arousal  → 明るさ
    /// ・Dominance→ 低いほど暗く沈む
    /// 感情を測っていると感じさせないよう、変化はゆっくり・控えめにする。
    /// </summary>
    public sealed class BackgroundView : MonoBehaviour, IGameView
    {
        [SerializeField] private GradientGraphic gradient;
        [SerializeField] private EffectConfig effectConfig;

        private GameConfig _config;
        private Color _targetTop, _targetBottom;
        private Color _top, _bottom;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            events.EmotionUpdated += OnEmotionUpdated;
            events.ScreenChanged += OnScreenChanged;
            _top = _targetTop = config.backgroundTop;
            _bottom = _targetBottom = config.backgroundBottom;
            gradient.SetColors(_top, _bottom);
        }

        public void Unbind(GameEvents events)
        {
            events.EmotionUpdated -= OnEmotionUpdated;
            events.ScreenChanged -= OnScreenChanged;
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen != GameScreen.Title) return;
            _targetTop = _config.backgroundTop;
            _targetBottom = _config.backgroundBottom;
        }

        private void OnEmotionUpdated(EmotionState s)
        {
            if (effectConfig == null || s.AnswerCount == 0)
            {
                _targetTop = _config.backgroundTop;
                _targetBottom = _config.backgroundBottom;
                return;
            }
            var c = effectConfig;
            float strength = Mathf.Abs(s.Valence) * c.backgroundStrength;
            Color top = Color.Lerp(_config.backgroundTop, s.Valence >= 0f ? c.warmTop : c.coolTop, strength);
            Color bottom = Color.Lerp(_config.backgroundBottom, s.Valence >= 0f ? c.warmBottom : c.coolBottom, strength);

            float bright = EffectConfig.Lerp(c.backgroundBrightness, (s.Arousal + 1f) * 0.5f);
            float depth = 1f - c.backgroundDominanceDepth * Mathf.Clamp01(-s.Dominance);
            _targetTop = Scale(top, bright * depth);
            _targetBottom = Scale(bottom, bright * depth);
        }

        private static Color Scale(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

        private void Update()
        {
            if (_config == null) return;
            float speed = effectConfig != null ? effectConfig.backgroundLerpSpeed : 0.6f;
            float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
            _top = Color.Lerp(_top, _targetTop, k);
            _bottom = Color.Lerp(_bottom, _targetBottom, k);
            gradient.SetColors(_top, _bottom);
        }
    }
}
