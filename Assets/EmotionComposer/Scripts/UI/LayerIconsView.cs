using System;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 曲の構成要素(パッド/ベース/ドラム…)のアイコン。回答するたびに1つずつ点灯する。
    /// </summary>
    public sealed class LayerIconsView : MonoBehaviour, IGameView
    {
        [Serializable]
        public sealed class Icon
        {
            public RectTransform rect;
            public RoundedRectGraphic background;
            public TMP_Text label;
        }

        [SerializeField] private Icon[] icons;
        [Tooltip("点灯した瞬間の拡大率")]
        [SerializeField] private float popScale = 1.3f;
        [Tooltip("点灯時の背景の不透明度")]
        [SerializeField, Range(0f, 1f)] private float litAlpha = 0.9f;
        [Tooltip("点灯時の文字色")]
        [SerializeField] private Color litTextColor = new Color(0.08f, 0.09f, 0.16f);

        private GameConfig _config;
        private int _lit;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            events.LayerCountChanged += OnLayerCountChanged;
            events.ScreenChanged += OnScreenChanged;
            for (int i = 0; i < icons.Length; i++)
            {
                string name = (config.layerNames != null && i < config.layerNames.Length) ? config.layerNames[i] : $"#{i + 1}";
                icons[i].label.text = name;
            }
            SetLit(0, false);
        }

        public void Unbind(GameEvents events)
        {
            events.LayerCountChanged -= OnLayerCountChanged;
            events.ScreenChanged -= OnScreenChanged;
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.Title) SetLit(0, false);
        }

        private void OnLayerCountChanged(int count) => SetLit(count, true);

        private void SetLit(int count, bool animate)
        {
            int prev = _lit;
            _lit = Mathf.Clamp(count, 0, icons.Length);
            if (!animate) return;
            for (int i = prev; i < _lit; i++)
            {
                icons[i].rect.localScale = new Vector3(popScale, popScale, 1f);
            }
        }

        private void Update()
        {
            if (_config == null) return;
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-_config.colorLerpSpeed * dt);
            float ks = 1f - Mathf.Exp(-_config.scaleLerpSpeed * dt);
            for (int i = 0; i < icons.Length; i++)
            {
                bool lit = i < _lit;
                Color bg = lit ? _config.accentColor : _config.inactiveColor;
                if (lit) bg.a = litAlpha;
                icons[i].background.color = Color.Lerp(icons[i].background.color, bg, k);
                icons[i].label.color = Color.Lerp(icons[i].label.color, lit ? litTextColor : _config.subTextColor, k);
                float s = Mathf.Lerp(icons[i].rect.localScale.x, 1f, ks);
                icons[i].rect.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
