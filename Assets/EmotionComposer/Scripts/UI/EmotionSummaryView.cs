using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using TMPro;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 結果画面で、推定した気持ちを3つの値(快さ・高ぶり・強さ)として、
    /// 両端の言葉と短いバーの上の印で見せる。数字は出さない。
    /// 「合っているか」に答えたあとで出す(値を先に見せると、判定がそれに引っぱられるため)。
    /// 出るときは、印が真ん中から順にすべり出る。
    /// </summary>
    public sealed class EmotionSummaryView : MonoBehaviour, IGameView
    {
        [System.Serializable]
        public sealed class Row
        {
            public SamAxis axis;
            [Tooltip("バーの中で印が動く範囲(このRectTransformの左端〜右端)")]
            public RectTransform track;
            public RectTransform marker;
        }

        [Tooltip("表示/非表示を切り替える部分(答えるまで隠す)")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Row[] rows;
        [Tooltip("印が動き出すまでの間隔(行ごと、秒)")]
        [SerializeField] private float stagger = 0.18f;
        [Tooltip("印がすべり出る時間(秒)")]
        [SerializeField] private float slideSeconds = 0.8f;

        private EmotionState _state;
        private float _shownAt = -1f;

        public void Bind(GameEvents events, GameConfig config)
        {
            events.EmotionUpdated += OnEmotionUpdated;
            events.ScreenChanged += OnScreenChanged;
            events.FitRated += OnFitRated;
            SetAll(0f);
            if (panel != null) panel.SetActive(false);
        }

        public void Unbind(GameEvents events)
        {
            events.EmotionUpdated -= OnEmotionUpdated;
            events.ScreenChanged -= OnScreenChanged;
            events.FitRated -= OnFitRated;
        }

        /// <summary>今パネルを出しているか(確認用)</summary>
        public bool IsShown => _shownAt >= 0f;

        private void OnEmotionUpdated(EmotionState s) => _state = s;

        private void OnScreenChanged(GameScreen screen)
        {
            // 画面が変わったら隠す(結果画面に入っても、答えるまでは出さない)
            _shownAt = -1f;
            SetAll(0f);
            if (panel != null) panel.SetActive(false);
        }

        private void OnFitRated(int rating)
        {
            if (_shownAt >= 0f) return; // 答え直したときは出し直さない
            if (panel != null) panel.SetActive(true);
            _shownAt = Time.unscaledTime;
            SetAll(0f);
        }

        private void Update()
        {
            if (_shownAt < 0f || rows == null) return;
            float t = Time.unscaledTime - _shownAt;
            for (int i = 0; i < rows.Length; i++)
            {
                float k = Mathf.Clamp01((t - i * stagger) / Mathf.Max(0.01f, slideSeconds));
                k = 1f - (1f - k) * (1f - k) * (1f - k); // だんだんゆっくり止まる
                SetRow(rows[i], _state.Get(rows[i].axis) * k);
            }
        }

        private void SetAll(float value)
        {
            if (rows == null) return;
            foreach (var r in rows) SetRow(r, value);
        }

        /// <summary>value(-1〜+1)の位置に印を置く</summary>
        private static void SetRow(Row r, float value)
        {
            if (r?.track == null || r.marker == null) return;
            float w = r.track.rect.width;
            float x = Mathf.Lerp(0f, w, (Mathf.Clamp(value, -1f, 1f) + 1f) * 0.5f);
            var p = r.marker.anchoredPosition;
            p.x = x;
            r.marker.anchoredPosition = p;
        }
    }
}
