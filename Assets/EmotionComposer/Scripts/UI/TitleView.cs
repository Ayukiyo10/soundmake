using EmotionComposer.Core;
using EmotionComposer.Data;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>タイトル画面。スタートボタンで開始を要求する。</summary>
    public sealed class TitleView : ScreenView
    {
        [SerializeField] private Button startButton;

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            startButton.onClick.AddListener(OnStartClicked);
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            if (startButton != null) startButton.onClick.RemoveListener(OnStartClicked);
        }

        private void OnStartClicked() => Events.RequestStart();

        // ---- タイトル画像(UiArt に絵があるときだけ。シーンを作り直さなくても使えるよう、ここで作る) ----
        private Image _titleImage;
        private RectTransform _titleRt, _titleText, _subtitle;

        protected override void Update()
        {
            base.Update();
            var art = Config != null ? Config.uiArt : null;
            if (art == null) return;
            if (_titleText == null) _titleText = transform.Find("TitleText") as RectTransform ?? FindDeep(transform, "TitleText");
            if (_subtitle == null) _subtitle = FindDeep(transform, "Subtitle");

            bool useImage = art.titleImage != null;
            if (_titleText != null && _titleText.gameObject.activeSelf == useImage) _titleText.gameObject.SetActive(!useImage);
            if (_subtitle != null)
            {
                bool showSub = !(useImage && art.hideTitleSubtitle);
                if (_subtitle.gameObject.activeSelf != showSub) _subtitle.gameObject.SetActive(showSub);
            }
            if (!useImage)
            {
                if (_titleImage != null) _titleImage.enabled = false;
                return;
            }

            if (_titleImage == null)
            {
                var go = new GameObject("TitleImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = gameObject.layer;
                _titleRt = (RectTransform)go.transform;
                var parent = _titleText != null ? _titleText.parent : transform;
                _titleRt.SetParent(parent, false);
                if (_titleText != null)
                {
                    _titleRt.SetSiblingIndex(_titleText.GetSiblingIndex());
                    _titleRt.anchorMin = _titleText.anchorMin;
                    _titleRt.anchorMax = _titleText.anchorMax;
                }
                else _titleRt.anchorMin = _titleRt.anchorMax = new Vector2(0.5f, 0.5f);
                _titleRt.pivot = new Vector2(0.5f, 0.5f);
                _titleImage = go.GetComponent<Image>();
                _titleImage.raycastTarget = false;
                _titleImage.preserveAspect = true;
            }
            _titleImage.enabled = true;
            if (_titleImage.sprite != art.titleImage) _titleImage.sprite = art.titleImage;
            _titleRt.sizeDelta = art.titleImage.rect.size * art.titleImageScale;

            // 元のタイトルの文字の中心に合わせる
            Vector2 basePos = Vector2.zero;
            if (_titleText != null)
            {
                var r = _titleText.rect;
                basePos = _titleText.anchoredPosition + new Vector2((0.5f - _titleText.pivot.x) * r.width, (0.5f - _titleText.pivot.y) * r.height);
            }
            float bob = Mathf.Sin(Time.unscaledTime * 1.2f) * art.titleImageBob;
            _titleRt.anchoredPosition = basePos + art.titleImageOffset + new Vector2(0f, bob);
        }

        private static RectTransform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c as RectTransform;
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
