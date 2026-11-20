using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 質問の前に、キャラクターが話しかけて遊び方を説明する画面。
    /// ・台詞は DialogueConfig に書く(1要素 = 1回のクリックで送る1画面ぶん)
    /// ・文字は1文字ずつ出る。表示中にクリックすると全部出し、出し終わったらクリックで次へ
    /// ・最後の台詞のあとにクリック、または「スキップ」で質問に進む
    /// ・キャラクターの絵が未設定のあいだは、仮の絵(図形)を出す
    /// </summary>
    public sealed class IntroView : ScreenView
    {
        [SerializeField] private DialogueConfig dialogue;
        [Tooltip("画面全体を覆う透明なボタン(どこをクリックしても進む)")]
        [SerializeField] private Button advanceButton;
        [SerializeField] private Button skipButton;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text nameText;
        [Tooltip("名前の欄(名前が空なら隠す)")]
        [SerializeField] private GameObject namePlate;
        [Tooltip("1つの台詞を出し終えたときに点滅させる印(▼)")]
        [SerializeField] private Graphic advanceMark;
        [SerializeField] private Image characterImage;
        [Tooltip("絵がないときの仮の絵")]
        [SerializeField] private RectTransform placeholderFigure;

        [Header("動き")]
        [SerializeField] private float bobAmplitude = 8f;
        [SerializeField] private float bobSpeed = 1.6f;
        [Tooltip("話している間、キャラクターを小さく弾ませる大きさ")]
        [SerializeField] private float talkBounce = 0.03f;

        private int _line;
        private float _visible;
        private int _length;
        private bool _finished;
        private Vector2 _figureBase, _imageBase, _placeholderBase;
        private RectTransform _figureRt;

        private bool Typing => _visible < _length;

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            if (advanceButton != null) advanceButton.onClick.AddListener(OnAdvance);
            if (skipButton != null) skipButton.onClick.AddListener(Finish);
            // 揺らす前の位置を覚えておく(画面に入るたびに覚え直すと、ずれていくため)
            if (characterImage != null) _imageBase = characterImage.rectTransform.anchoredPosition;
            if (placeholderFigure != null) _placeholderBase = placeholderFigure.anchoredPosition;
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            if (advanceButton != null) advanceButton.onClick.RemoveListener(OnAdvance);
            if (skipButton != null) skipButton.onClick.RemoveListener(Finish);
        }

        protected override void OnScreenChanged(GameScreen screen, bool visible, bool changed)
        {
            if (!visible || !changed) return;
            ApplyCharacter();
            _finished = false;
            _line = -1;
            NextLine();
        }

        private void ApplyCharacter()
        {
            bool hasSprite = dialogue != null && dialogue.characterSprite != null;
            if (characterImage != null)
            {
                characterImage.sprite = hasSprite ? dialogue.characterSprite : null;
                characterImage.enabled = hasSprite;
            }
            if (placeholderFigure != null) placeholderFigure.gameObject.SetActive(!hasSprite);
            _figureRt = hasSprite ? characterImage.rectTransform : placeholderFigure;
            _figureBase = hasSprite ? _imageBase : _placeholderBase;

            string speaker = dialogue != null ? dialogue.speakerName : "";
            if (nameText != null) nameText.text = speaker;
            if (namePlate != null) namePlate.SetActive(!string.IsNullOrEmpty(speaker));
            if (skipButton != null) skipButton.gameObject.SetActive(dialogue == null || dialogue.showSkipButton);
            if (skipButton != null && dialogue != null)
            {
                var label = skipButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = dialogue.skipLabel;
            }
        }

        private void OnAdvance()
        {
            if (!IsVisible || _finished) return;
            if (Typing)
            {
                // 表示中なら、まず全部出す
                _visible = _length;
                if (bodyText != null) bodyText.maxVisibleCharacters = _length;
                return;
            }
            NextLine();
        }

        private void NextLine()
        {
            var lines = dialogue != null ? dialogue.lines : null;
            do
            {
                _line++;
            } while (lines != null && _line < lines.Count && string.IsNullOrWhiteSpace(lines[_line]));

            if (lines == null || _line >= lines.Count)
            {
                Finish();
                return;
            }

            string text = lines[_line];
            if (bodyText != null)
            {
                bodyText.text = text;
                bodyText.ForceMeshUpdate();
                _length = bodyText.textInfo.characterCount;
                bool instant = dialogue.charactersPerSecond <= 0f;
                _visible = instant ? _length : 0f;
                bodyText.maxVisibleCharacters = instant ? _length : 0;
            }
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            Events.RequestIntroFinish();
        }

        protected override void Update()
        {
            base.Update();
            if (!IsVisible) return;
            float dt = Time.unscaledDeltaTime;

            if (Typing && bodyText != null && dialogue != null)
            {
                _visible = Mathf.Min(_length, _visible + dialogue.charactersPerSecond * dt);
                bodyText.maxVisibleCharacters = Mathf.FloorToInt(_visible);
            }

            if (advanceMark != null)
            {
                // 出し終えたら ▼ をゆっくり点滅
                var c = advanceMark.color;
                c.a = Typing || _finished ? 0f : 0.45f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f);
                advanceMark.color = c;
            }

            if (_figureRt != null)
            {
                float t = Time.unscaledTime;
                _figureRt.anchoredPosition = _figureBase + new Vector2(0f, Mathf.Sin(t * bobSpeed) * bobAmplitude);
                float s = 1f + (Typing ? Mathf.Abs(Mathf.Sin(t * 14f)) * talkBounce : 0f);
                _figureRt.localScale = new Vector3(s, 2f - s, 1f);
            }
        }
    }
}
