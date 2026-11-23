using EmotionComposer.Core;
using EmotionComposer.Data;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// ボタンの見た目を UiArtConfig の絵に差し替える。絵がなければプログラムで描いたボタンのまま。
    /// ・マウスを乗せた/押したときの絵があれば絵を切り替え、なければ色を少し変える
    /// ・「曲を聴く」ボタンは、曲を流している間「止める」の絵に変わる(絵があれば)
    /// </summary>
    public sealed class ArtButton : MonoBehaviour, IGameView
    {
        [SerializeField] private ButtonKind kind;
        [SerializeField] private Button button;
        [Tooltip("プログラムで描いたボタンの形")]
        [SerializeField] private Graphic shape;
        [Tooltip("絵を出す Image")]
        [SerializeField] private Image art;
        [Tooltip("ボタンの文字")]
        [SerializeField] private Graphic label;

        private GameConfig _config;
        private bool _playing;
        private bool _saved;
        private Selectable.Transition _origTransition;
        private bool _usingSpriteSwap;
        private UiArtConfig.ButtonArt _current;
        private bool _layoutSaved;
        private Vector3 _baseScale;
        private Vector2 _labelBasePos;
        private Vector3 _labelBaseScale;
        private Color _labelBaseColor;
        private bool _labelColored;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            if (kind == ButtonKind.Play) events.SongPlaybackChanged += OnPlayback;
            Apply();
        }

        public void Unbind(GameEvents events)
        {
            if (kind == ButtonKind.Play) events.SongPlaybackChanged -= OnPlayback;
        }

        private void OnPlayback(bool playing)
        {
            _playing = playing;
            Apply();
        }

        private void Apply()
        {
            if (button == null) return;
            if (!_saved)
            {
                _origTransition = button.transition;
                _saved = true;
            }
            UiArtConfig ui = _config != null ? _config.uiArt : null;
            UiArtConfig.ButtonArt a = null;
            if (ui != null) a = kind == ButtonKind.Play ? ui.GetPlayButton(_playing) : ui.GetButton(kind);
            _current = a;
            bool use = a != null && a.normal != null && art != null;

            if (art != null)
            {
                art.enabled = use;
                art.sprite = use ? a.normal : null;
                art.color = Color.white;
            }
            if (shape != null) shape.enabled = !use;
            if (label != null) label.enabled = !(use && a.hideLabel);

            _usingSpriteSwap = use && (a.hover != null || a.pressed != null);
            button.targetGraphic = use ? art : shape;
            if (_usingSpriteSwap)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState
                {
                    highlightedSprite = a.hover != null ? a.hover : a.normal,
                    pressedSprite = a.pressed != null ? a.pressed : (a.hover != null ? a.hover : a.normal),
                    selectedSprite = a.normal,
                    disabledSprite = a.normal,
                };
            }
            else
            {
                button.transition = _origTransition;
            }
        }

        /// <summary>UiArt の「大きさ・文字の位置・文字の色」を反映(プレイ中に変えてもすぐ変わる)</summary>
        private void ApplyLayout()
        {
            var rt = transform as RectTransform;
            var lrt = label != null ? label.rectTransform : null;
            if (!_layoutSaved)
            {
                _baseScale = transform.localScale;
                if (lrt != null)
                {
                    _labelBasePos = lrt.anchoredPosition;
                    _labelBaseScale = lrt.localScale;
                    _labelBaseColor = label.color;
                }
                _layoutSaved = true;
            }
            var a = _current;
            float size = a != null ? a.size : 1f;
            var sc = _baseScale * size;
            if (rt != null && rt.localScale != sc) rt.localScale = sc;

            if (lrt == null) return;
            var pos = _labelBasePos + (a != null ? a.labelOffset : Vector2.zero);
            if (lrt.anchoredPosition != pos) lrt.anchoredPosition = pos;
            var lsc = _labelBaseScale * (a != null ? a.labelSize : 1f);
            if (lrt.localScale != lsc) lrt.localScale = lsc;

            if (a != null && a.changeLabelColor)
            {
                var c = a.labelColor;
                c.a = _labelBaseColor.a * a.labelColor.a;
                if (label.color != c) label.color = c;
                _labelColored = true;
            }
            else if (_labelColored)
            {
                label.color = _labelBaseColor;
                _labelColored = false;
            }
        }

        private void Update()
        {
            if (_config != null) ApplyLayout();
            // 絵を切り替える方式のときは色が変わらないので、押せない間は自分で薄くする
            if (!_usingSpriteSwap || art == null || button == null) return;
            float a = button.IsInteractable() ? 1f : 0.5f;
            if (!Mathf.Approximately(art.color.a, a)) art.color = new Color(1f, 1f, 1f, a);
        }
    }
}
