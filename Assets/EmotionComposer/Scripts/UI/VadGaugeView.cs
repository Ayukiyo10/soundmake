using System;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 推定中の V/A/D をゲージで表示する。動きは SmoothDamp で滑らかに。
    /// 既定では左から伸びる1本のバー(数値・マーカーなし)で「曲の性質」として見せる。
    /// bipolar を有効にすると中央から左右に伸びる表示になる(デバッグ用)。
    /// 数値テキストやマーカーは未設定でも動く。
    /// </summary>
    public sealed class VadGaugeView : MonoBehaviour, IGameView
    {
        [Serializable]
        public sealed class Row
        {
            public SamAxis axis;
            [Tooltip("ゲージの塗り部分(アンカーで伸縮)")]
            public RectTransform fill;
            public RoundedRectGraphic fillGraphic;
            public TMP_Text valueText;
            [Tooltip("回答済みの値を示す印(その軸の問題数ぶん)")]
            public RectTransform[] markers;

            [NonSerialized] public float target;
            [NonSerialized] public float current;
            [NonSerialized] public float velocity;
            [NonSerialized] public int markerCount;
            [NonSerialized] public int shownValue = int.MinValue;
        }

        [SerializeField] private Row[] rows;
        [Tooltip("true: 中央から左右に伸びる / false: 左から伸びる")]
        [SerializeField] private bool bipolar;

        private GameConfig _config;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            events.ScreenChanged += OnScreenChanged;
            events.EmotionUpdated += OnEmotionUpdated;
            events.AnswerConfirmed += OnAnswerConfirmed;
            foreach (var r in rows)
            {
                if (r.fillGraphic != null) r.fillGraphic.color = config.GetAxisColor(r.axis);
            }
            ResetAll();
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.EmotionUpdated -= OnEmotionUpdated;
            events.AnswerConfirmed -= OnAnswerConfirmed;
        }

        private void ResetAll()
        {
            foreach (var r in rows)
            {
                r.target = r.current = r.velocity = 0f;
                r.markerCount = 0;
                if (r.markers != null) foreach (var m in r.markers) m.gameObject.SetActive(false);
                ApplyRow(r);
            }
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.Title) ResetAll();
        }

        private void OnEmotionUpdated(EmotionState s)
        {
            foreach (var r in rows) r.target = s.HasAxis(r.axis) ? s.Get(r.axis) : 0f;
        }

        private void OnAnswerConfirmed(AnswerRecord rec)
        {
            foreach (var r in rows)
            {
                if (r.axis != rec.Axis || r.markers == null || r.markerCount >= r.markers.Length) continue;
                var m = r.markers[r.markerCount++];
                float x = 0.5f + rec.Normalized * 0.5f;
                m.anchorMin = new Vector2(x, m.anchorMin.y);
                m.anchorMax = new Vector2(x, m.anchorMax.y);
                m.anchoredPosition = new Vector2(0f, m.anchoredPosition.y);
                m.gameObject.SetActive(true);
            }
        }

        private void Update()
        {
            if (_config == null) return;
            float dt = Time.unscaledDeltaTime;
            foreach (var r in rows)
            {
                r.current = Mathf.SmoothDamp(r.current, r.target, ref r.velocity, _config.gaugeSmoothTime, Mathf.Infinity, dt);
                ApplyRow(r);
            }
        }

        private void ApplyRow(Row r)
        {
            float v = Mathf.Clamp(r.current, -1f, 1f);
            float a, b;
            if (bipolar)
            {
                a = 0.5f + Mathf.Min(0f, v) * 0.5f;
                b = 0.5f + Mathf.Max(0f, v) * 0.5f;
            }
            else
            {
                a = 0f;
                b = (v + 1f) * 0.5f;
            }
            r.fill.anchorMin = new Vector2(a, 0f);
            r.fill.anchorMax = new Vector2(b, 1f);
            r.fill.offsetMin = Vector2.zero;
            r.fill.offsetMax = Vector2.zero;

            // 表示する数値が変わったときだけ文字列を作り直す
            int shown = Mathf.RoundToInt(v * 100f);
            if (shown != r.shownValue && r.valueText != null)
            {
                r.shownValue = shown;
                r.valueText.text = (shown / 100f).ToString("+0.00;-0.00;0.00");
            }
        }
    }
}
