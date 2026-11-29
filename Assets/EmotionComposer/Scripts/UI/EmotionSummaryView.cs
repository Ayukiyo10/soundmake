using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        private GameConfig _config;
        private float _shownAt = -1f;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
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
            ApplyMarkerArt();
            float t = Time.unscaledTime - _shownAt;
            for (int i = 0; i < rows.Length; i++)
            {
                float k = Mathf.Clamp01((t - i * stagger) / Mathf.Max(0.01f, slideSeconds));
                k = 1f - (1f - k) * (1f - k) * (1f - k); // だんだんゆっくり止まる
                SetRow(rows[i], _state.Get(rows[i].axis) * k);
            }
        }

        /// <summary>UiArt に印の絵があれば、丸の代わりにその絵を出す(シーンを作り直さなくても使えるよう、ここで作る)</summary>
        private void ApplyMarkerArt()
        {
            var art = _config != null ? _config.uiArt : null;
            if (art == null) return;
            foreach (var r in rows)
            {
                if (r?.marker == null) continue;
                var sprite = art.GetSummaryMarker(r.axis);
                var circle = r.marker.GetComponent<Graphic>();
                var t = r.marker.Find("MarkerImage");
                if (sprite == null)
                {
                    if (circle != null) circle.enabled = true;
                    if (t != null) t.gameObject.SetActive(false);
                    continue;
                }
                if (t == null)
                {
                    var go = new GameObject("MarkerImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = r.marker.gameObject.layer;
                    t = go.transform;
                    t.SetParent(r.marker, false);
                    var rt0 = (RectTransform)t;
                    rt0.anchorMin = rt0.anchorMax = rt0.pivot = new Vector2(0.5f, 0.5f);
                    var im0 = go.GetComponent<Image>();
                    im0.raycastTarget = false;
                    im0.preserveAspect = true;
                }
                t.gameObject.SetActive(true);
                var rt = (RectTransform)t;
                rt.sizeDelta = art.summaryMarkerSize;
                rt.anchoredPosition = art.summaryMarkerOffset;
                var img = t.GetComponent<Image>();
                if (img.sprite != sprite) img.sprite = sprite;
                img.color = art.tintSummaryMarker && circle != null ? new Color(circle.color.r, circle.color.g, circle.color.b, 1f) : Color.white;
                if (circle != null) circle.enabled = false;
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
