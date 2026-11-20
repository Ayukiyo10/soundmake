using System;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 9段階の選択肢1つぶん。ピクトグラム(1,3,5,7,9)か、間の点(2,4,6,8)を持つ。
    /// </summary>
    public sealed class SamSlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("回答値(1〜9)")]
        [SerializeField] private int value = 1;
        [SerializeField] private Button button;
        [Tooltip("拡大縮小させる見た目部分")]
        [SerializeField] private RectTransform visual;
        [Tooltip("ピクトグラム(間の点の場合は空)")]
        [SerializeField] private SamPictogramGraphic pictogram;
        [Tooltip("間の点(ピクトグラムの場合は空)")]
        [SerializeField] private CircleGraphic dot;
        [Tooltip("選択時の下地")]
        [SerializeField] private RoundedRectGraphic highlight;
        [Tooltip("人形の絵(SamArt に絵があるときだけ表示し、プログラムの人形の代わりにする)")]
        [SerializeField] private Image pictureImage;
        [Tooltip("点の絵(SamArt に絵があるときだけ表示し、丸い点の代わりにする)")]
        [SerializeField] private Image dotImage;

        private GameConfig _config;
        private Action<int> _onClick;
        private bool _selected;
        private bool _hover;
        private Color _axisColor = Color.white;
        private float _scale = 1f;
        private float _scaleVelocity;
        private bool _dotBaseSaved;
        private Vector2 _dotBase, _dotImageBase;

        public int Value => value;
        public RectTransform Visual => visual;

        public void Initialize(GameConfig config, Action<int> onClick)
        {
            _config = config;
            _onClick = onClick;
            button.onClick.RemoveListener(HandleClick);
            button.onClick.AddListener(HandleClick);
        }

        /// <summary>問題の軸に合わせて見た目を変える。</summary>
        public void SetAxis(SamAxis axis, Color axisColor)
        {
            _axisColor = axisColor;
            float level = (value - EmotionMath.MinAnswer) / (float)(EmotionMath.MaxAnswer - EmotionMath.MinAnswer);
            SamArtConfig art = _config != null ? _config.samArt : null;

            if (pictogram != null)
            {
                pictogram.Set(axis, level, axisColor);
                Sprite sp = art != null ? art.GetPicture(axis, value) : null;
                bool useImage = sp != null && pictureImage != null;
                pictogram.enabled = !useImage;
                if (pictureImage != null)
                {
                    pictureImage.enabled = useImage;
                    pictureImage.sprite = sp;
                    pictureImage.color = useImage && art.tintPictures ? axisColor : Color.white;
                }
            }
            if (dot != null)
            {
                // 点の高さを質問の種類ごとに変える(元の位置を最初に覚えておく)
                if (!_dotBaseSaved)
                {
                    _dotBase = dot.rectTransform.anchoredPosition;
                    if (dotImage != null) _dotImageBase = dotImage.rectTransform.anchoredPosition;
                    _dotBaseSaved = true;
                }
                var raise = new Vector2(0f, art != null ? art.GetDotRaise(axis) : 0f);
                dot.rectTransform.anchoredPosition = _dotBase + raise;
                if (dotImage != null) dotImage.rectTransform.anchoredPosition = _dotImageBase + raise;

                dot.color = axisColor;
                Sprite sp = art != null ? art.GetDot(axis, value) : null;
                bool useImage = sp != null && dotImage != null;
                dot.enabled = !useImage;
                if (dotImage != null)
                {
                    dotImage.enabled = useImage;
                    dotImage.sprite = sp;
                    dotImage.color = useImage && art.tintDots ? axisColor : Color.white;
                    if (useImage) dotImage.rectTransform.sizeDelta = new Vector2(art.dotSize, art.dotSize);
                }
            }
            if (highlight != null)
            {
                var c = axisColor;
                c.a = 0f;
                highlight.color = c;
            }
        }

        public void SetSelected(bool selected) => _selected = selected;

        /// <summary>ばねで弾ませる(velocity が大きいほど大きく弾む)</summary>
        public void Pop(float velocity) => _scaleVelocity += velocity;

        /// <summary>演出を出す位置(ワールド座標)</summary>
        public Vector3 WorldPosition => visual.position;

        private void HandleClick() => _onClick?.Invoke(value);

        public void OnPointerEnter(PointerEventData eventData) => _hover = true;
        public void OnPointerExit(PointerEventData eventData) => _hover = false;

        private void OnDisable() => _hover = false;

        private void Update()
        {
            if (_config == null) return;
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-_config.scaleLerpSpeed * dt);

            // ばね(弾み)で目標の大きさに近づける。dt が大きすぎると発散するので上限を付ける
            float targetScale = _selected ? _config.selectedScale : (_hover ? _config.hoverScale : 1f);
            float sdt = Mathf.Min(dt, 1f / 30f);
            _scaleVelocity += (_config.popStiffness * (targetScale - _scale) - _config.popDamping * _scaleVelocity) * sdt;
            _scale += _scaleVelocity * sdt;
            visual.localScale = new Vector3(_scale, _scale, 1f);

            if (highlight != null)
            {
                var c = _axisColor;
                float targetA = _selected ? _config.selectedHighlightAlpha : (_hover ? _config.hoverHighlightAlpha : 0f);
                c.a = Mathf.Lerp(highlight.color.a, targetA, k);
                highlight.color = c;
            }
        }
    }
}
