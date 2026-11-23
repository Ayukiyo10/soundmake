using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 会話の台詞の枠・名前の札を UiArtConfig の絵に差し替える。絵がなければプログラムで描いた形のまま。
    /// 絵に合わせて文字の色も変えられる(UiArt の「文字の色を変える」)。
    /// </summary>
    public sealed class ArtPanel : MonoBehaviour, IGameView
    {
        [SerializeField] private PanelKind kind;
        [Tooltip("プログラムで描いた形")]
        [SerializeField] private Graphic shape;
        [Tooltip("絵を出す Image")]
        [SerializeField] private Image art;
        [Tooltip("中の文字(色を変えるとき用)")]
        [SerializeField] private TMP_Text text;

        private bool _saved;
        private Color _origTextColor;

        public void Bind(GameEvents events, GameConfig config)
        {
            if (!_saved && text != null)
            {
                _origTextColor = text.color;
                _saved = true;
            }
            UiArtConfig ui = config != null ? config.uiArt : null;
            Sprite sprite = ui != null ? ui.GetPanel(kind) : null;
            bool use = sprite != null && art != null;

            if (art != null)
            {
                art.enabled = use;
                art.sprite = sprite;
            }
            if (shape != null) shape.enabled = !use;
            if (text != null)
            {
                bool recolor = use && ui.overrideTextColors;
                text.color = !recolor ? _origTextColor : (kind == PanelKind.NamePlate ? ui.nameTextColor : ui.bodyTextColor);
            }
        }

        public void Unbind(GameEvents events) { }
    }
}
