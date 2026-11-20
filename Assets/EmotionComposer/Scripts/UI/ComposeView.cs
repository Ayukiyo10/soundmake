using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>作曲演出画面(進行バーとメッセージ)。</summary>
    public sealed class ComposeView : ScreenView
    {
        [SerializeField] private TMP_Text messageText;
        [Tooltip("横方向に伸びる進行バー(アンカーで伸縮)")]
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private string message = "あなたの曲を組み立てています";
        [Tooltip("「…」が1つ増える間隔(秒)")]
        [SerializeField] private float dotInterval = 0.4f;

        private float _progress;
        private int _lastDots = -1;
        private string[] _texts; // 「・」の数ごとの文字列(毎回作らないよう用意しておく)

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            events.ComposeProgress += OnProgress;
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            events.ComposeProgress -= OnProgress;
        }

        private void OnProgress(float t)
        {
            _progress = Mathf.Clamp01(t);
            progressFill.anchorMax = new Vector2(_progress, progressFill.anchorMax.y);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsVisible) return;
            int dots = (int)(Time.unscaledTime / Mathf.Max(0.05f, dotInterval)) % 4;
            if (dots != _lastDots)
            {
                _lastDots = dots;
                if (_texts == null)
                {
                    _texts = new string[4];
                    for (int i = 0; i < 4; i++) _texts[i] = message + new string('・', i);
                }
                messageText.text = _texts[dots];
            }
        }
    }
}
