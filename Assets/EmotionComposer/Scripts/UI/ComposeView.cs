using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>作曲演出画面(進行バーとメッセージ)。</summary>
    public sealed class ComposeView : ScreenView
    {
        [SerializeField] private TMP_Text messageText;
        [Tooltip("横方向に伸びる進行バー(アンカーで伸縮)")]
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private string message = "あなたの曲を組み立てています";
        [Tooltip("メッセージのあとに増えていく記号。♪ ♫ ♬ ♩ ・ など。複数書くと順番に使う(例: ♪♫♬)")]
        [SerializeField] private string dotSymbols = "♪";
        [Tooltip("記号が1つ増える間隔(秒)")]
        [SerializeField] private float dotInterval = 0.4f;

        private Image _mohn;          // パラパラ漫画のモーン(UiArt に絵があるときだけ)
        private RectTransform _mohnRt;
        private float _shownAt;
        private bool _wasVisible;

        private float _progress;
        private int _lastDots = -1;
        private string[] _texts; // 記号の数ごとの文字列(毎回作らないよう用意しておく)
        private string _builtFor;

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
            if (!IsVisible) { _wasVisible = false; return; }
            if (!_wasVisible) { _wasVisible = true; _shownAt = Time.unscaledTime; }
            UpdateMohn();
            int dots = (int)(Time.unscaledTime / Mathf.Max(0.05f, dotInterval)) % 4;
            if (dots != _lastDots)
            {
                _lastDots = dots;
                string symbols = string.IsNullOrEmpty(dotSymbols) ? "・" : dotSymbols;
                if (_texts == null || _builtFor != symbols + message)
                {
                    _builtFor = symbols + message;
                    _texts = new string[4];
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < 4; i++)
                    {
                        _texts[i] = message + sb;
                        sb.Append(symbols[i % symbols.Length]);
                    }
                }
                messageText.text = _texts[dots];
            }
        }

        /// <summary>UiArt の composingFrames を順番に切り替えて表示する(シーンを作り直さなくても使えるよう、ここで作る)</summary>
        private void UpdateMohn()
        {
            var art = Config != null ? Config.uiArt : null;
            var frames = art != null ? art.composingFrames : null;
            int count = 0;
            if (frames != null) foreach (var f in frames) if (f != null) count++;
            if (count == 0)
            {
                if (_mohn != null) _mohn.enabled = false;
                return;
            }
            if (_mohn == null)
            {
                var go = new GameObject("ComposingMohn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = gameObject.layer;
                _mohnRt = (RectTransform)go.transform;
                _mohnRt.SetParent(transform, false);
                _mohnRt.SetAsFirstSibling(); // 文字より後ろ
                _mohnRt.anchorMin = _mohnRt.anchorMax = _mohnRt.pivot = new Vector2(0.5f, 0.5f);
                _mohn = go.GetComponent<Image>();
                _mohn.raycastTarget = false;
                _mohn.preserveAspect = true;
            }
            _mohn.enabled = true;

            float t = Time.unscaledTime - _shownAt;
            int index = (int)(t * Mathf.Max(0.1f, art.composingFps)) % count;
            Sprite sprite = null;
            foreach (var f in frames)
            {
                if (f == null) continue;
                if (index-- == 0) { sprite = f; break; }
            }
            if (_mohn.sprite != sprite) _mohn.sprite = sprite;

            float bob = Mathf.Sin(t * art.composingBobSpeed * Mathf.PI * 2f) * art.composingBob;
            _mohnRt.sizeDelta = art.composingSize;
            _mohnRt.anchoredPosition = art.composingOffset + new Vector2(0f, bob);
        }
    }
}
