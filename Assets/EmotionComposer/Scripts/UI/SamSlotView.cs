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
        private Image _selectImage;      // 選んだときの後ろの絵(SamArt に絵があるときだけ)
        private RectTransform _selectRt;
        private bool _useSelectImage;
        private SamAxis _selectAxis;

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

            // 選んだときの後ろの絵
            _selectAxis = axis;
            Sprite sel = art != null ? art.GetSelectBackground(axis, dot != null) : null;
            _useSelectImage = sel != null && highlight != null;
            if (_useSelectImage)
            {
                EnsureSelectImage(art.selectBackgroundPops);
                _selectImage.sprite = sel;
                var c = art.tintSelectBackground ? axisColor : Color.white;
                c.a = 0f;
                _selectImage.color = c;
            }
            if (_selectImage != null) _selectImage.enabled = _useSelectImage;
        }

        /// <summary>後ろの絵の Image を用意する(シーンを作り直さなくても使えるよう、なければここで作る)。</summary>
        private void EnsureSelectImage(bool pops)
        {
            Transform parent = pops ? visual : highlight.transform.parent;
            if (_selectImage == null)
            {
                var go = new GameObject("SelectImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = gameObject.layer;
                _selectRt = (RectTransform)go.transform;
                _selectImage = go.GetComponent<Image>();
                _selectImage.raycastTarget = false;
                _selectImage.preserveAspect = false;
            }
            if (_selectRt.parent != parent) _selectRt.SetParent(parent, false);
            // 人形・点より後ろ(弾ませるときは Visual の一番後ろ、そうでなければ下地のすぐ上)
            if (pops) _selectRt.SetAsFirstSibling();
            else _selectRt.SetSiblingIndex(highlight.transform.GetSiblingIndex() + 1);
            _selectRt.anchorMin = _selectRt.anchorMax = _selectRt.pivot = new Vector2(0.5f, 0.5f);
        }

        public void SetSelected(bool selected) => _selected = selected;

        /// <summary>ばねで弾ませる(velocity が大きいほど大きく弾む)</summary>
        public void Pop(float velocity) => _scaleVelocity += velocity;

        /// <summary>演出を出す位置(ワールド座標)</summary>
        public Vector3 WorldPosition => visual.position;

        private void HandleClick() { if (!_locked) _onClick?.Invoke(value); }

        private bool _locked;
        /// <summary>押せない・マウスを乗せても反応しない状態にする(決定してから次の質問が出るまで)</summary>
        public void SetLocked(bool locked)
        {
            _locked = locked;
            if (locked) _hover = false;
        }

        public void OnPointerEnter(PointerEventData eventData) => _hover = !_locked;
        public void OnPointerExit(PointerEventData eventData) => _hover = false;

        private void OnDisable() => _hover = false;

        private bool _picSaved;
        private Vector2 _picBase, _pictoBase;

        /// <summary>SamArt の「人形の絵の大きさ・位置」を反映(プレイ中に変えてもすぐ変わる)</summary>
        private void ApplyPictureSize()
        {
            if (dot != null) return; // 点の枠は対象外
            var art = _config.samArt;
            if (art == null) return;
            var pic = pictureImage != null ? pictureImage.rectTransform : null;
            var picto = pictogram != null ? pictogram.rectTransform : null;
            if (!_picSaved)
            {
                if (pic != null) _picBase = pic.anchoredPosition;
                if (picto != null) _pictoBase = picto.anchoredPosition;
                _picSaved = true;
            }
            var sc = new Vector3(art.pictureScale, art.pictureScale, 1f);
            if (pic != null)
            {
                if (pic.localScale != sc) pic.localScale = sc;
                var p = _picBase + art.pictureOffset;
                if (pic.anchoredPosition != p) pic.anchoredPosition = p;
            }
            if (picto != null)
            {
                if (picto.localScale != sc) picto.localScale = sc;
                var p = _pictoBase + art.pictureOffset;
                if (picto.anchoredPosition != p) picto.anchoredPosition = p;
            }
        }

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
            ApplyPictureSize();

            if (highlight != null)
            {
                var c = _axisColor;
                float targetA = _selected ? _config.selectedHighlightAlpha : (_hover ? _config.hoverHighlightAlpha : 0f);
                if (_useSelectImage) targetA = 0f; // 絵を使うときは角丸の四角は出さない
                c.a = Mathf.Lerp(highlight.color.a, targetA, k);
                highlight.color = c;
            }

            if (_useSelectImage && _selectImage != null)
            {
                var art = _config.samArt;
                var hlRt = highlight.rectTransform;
                // 絵の大きさは画像のピクセル数の半分(推奨サイズ 576x636 → 枠 288x318 ぴったり)。縦長・横長の絵もそのままの形で出す
                var sp = _selectImage.sprite;
                art.GetSelectBackgroundPlace(_selectAxis, dot != null, out float bgScale, out Vector2 bgOffset);
                Vector2 size = (sp != null ? sp.rect.size * 0.5f : hlRt.rect.size) * bgScale;
                _selectRt.sizeDelta = size;
                // 下地(Highlight)の中心に合わせる
                Vector3 centerWorld = hlRt.TransformPoint(hlRt.rect.center);
                var parentRt = (RectTransform)_selectRt.parent;
                Vector2 local = parentRt.InverseTransformPoint(centerWorld);
                local -= parentRt.rect.center; // anchor(0.5,0.5) 基準へ
                _selectRt.anchoredPosition = local + bgOffset;

                float targetA = _selected ? art.selectBackgroundAlpha : (_hover ? art.hoverBackgroundAlpha : 0f);
                var sc = _selectImage.color;
                sc.a = Mathf.Lerp(sc.a, targetA, k);
                _selectImage.color = sc;
            }
        }
    }
}
