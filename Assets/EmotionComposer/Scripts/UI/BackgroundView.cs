using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 背景グラデーション。推定中の感情に応じて、少しずつ色が変わる。
    /// ・Valence  → 暖色(快)/寒色(不快)へ寄せる
    /// ・Arousal  → 明るさ
    /// ・Dominance→ 低いほど暗く沈む
    /// 感情を測っていると感じさせないよう、変化はゆっくり・控えめにする。
    /// UiArtConfig に背景の絵があれば、グラデーションの上に絵を重ねる(画面ごとに切り替え、フェードする)。
    /// </summary>
    public sealed class BackgroundView : MonoBehaviour, IGameView
    {
        [SerializeField] private GradientGraphic gradient;
        [SerializeField] private EffectConfig effectConfig;
        [Tooltip("背景の絵を出す Image(2枚を交互に使ってフェードで切り替える)")]
        [SerializeField] private Image imageA;
        [SerializeField] private Image imageB;

        private Image _front, _back;
        private Sprite _shown;
        private float _fade = 1f; // 0→1 で切り替え中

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
            _front = imageA;
            _back = imageB;
            SetAlpha(imageA, 0f);
            SetAlpha(imageB, 0f);
            ShowBackground(GameScreen.Title, true);
        }

        public void Unbind(GameEvents events)
        {
            events.EmotionUpdated -= OnEmotionUpdated;
            events.ScreenChanged -= OnScreenChanged;
        }

        private void OnScreenChanged(GameScreen screen)
        {
            ShowBackground(screen, false);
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

        /// <summary>画面に合う背景の絵に切り替える(同じ絵なら何もしない)。</summary>
        private void ShowBackground(GameScreen screen, bool instant)
        {
            if (_front == null || _back == null) return;
            UiArtConfig art = _config != null ? _config.uiArt : null;
            Sprite next = art != null ? art.GetBackground(screen) : null;
            if (next == _shown) return;
            _shown = next;

            // 今の絵を後ろに回し、新しい絵を前に出してフェードイン(絵がなければフェードアウトだけ)
            var old = _front;
            _front = _back;
            _back = old;
            _front.sprite = next;
            _front.enabled = next != null;
            if (next != null)
            {
                var fitter = _front.GetComponent<AspectRatioFitter>();
                if (fitter != null) fitter.aspectRatio = next.rect.width / Mathf.Max(1f, next.rect.height);
            }
            _front.transform.SetAsLastSibling();
            float duration = art != null ? art.backgroundFade : 0.5f;
            _fade = instant || duration <= 0f ? 1f : 0f;
            ApplyFade();
        }

        private void ApplyFade()
        {
            float k = Mathf.SmoothStep(0f, 1f, _fade);
            SetAlpha(_front, _front.sprite != null ? k : 0f);
            // 前の絵は、新しい絵がない場合だけ消していく(ある場合は上に重なるので残しておく)
            SetAlpha(_back, _back.sprite != null ? (_front.sprite != null ? 1f : 1f - k) : 0f);
            if (_fade >= 1f && _front.sprite != null) SetAlpha(_back, 0f);
        }

        private static void SetAlpha(Graphic g, float a)
        {
            if (g == null) return;
            var c = g.color;
            if (Mathf.Approximately(c.a, a)) return;
            c.a = a;
            g.color = c;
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

            if (_fade < 1f && _front != null)
            {
                UiArtConfig art = _config.uiArt;
                float duration = art != null ? Mathf.Max(0.01f, art.backgroundFade) : 0.5f;
                _fade = Mathf.Min(1f, _fade + Time.unscaledDeltaTime / duration);
                ApplyFade();
            }
        }
    }
}
