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
    /// ・台詞ごとに表情と動きを変えられる。目を閉じた絵があればまばたき、口を開けた絵があれば口パクする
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

        [Header("台詞ごとの動きの大きさ")]
        [SerializeField] private float jumpHeight = 60f;
        [SerializeField] private float nodDepth = 18f;
        [SerializeField] private float shakeWidth = 12f;
        [SerializeField] private float popScale = 0.16f;
        [SerializeField] private float tiltAngle = 8f;

        private int _line;
        private float _visible;
        private int _length;
        private bool _finished;
        private Vector2 _figureBase, _imageBase, _placeholderBase;
        private Vector2 _imageSize;
        private RectTransform _figureRt;

        // 表情・まばたき・口パク・動き
        private DialogueConfig.Expression _expr;
        private float _nextBlink;
        private float _blinkLeft;
        private bool _mouthOpen;
        private float _mouthTimer;
        private DialogueConfig.Motion _motion;
        private float _motionTime;

        // 読み方の記録(キー選び用)
        private ReadingRecord _reading;
        private float _lineStart;

        private bool Typing => _visible < _length;

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            if (advanceButton != null) advanceButton.onClick.AddListener(OnAdvance);
            if (skipButton != null) skipButton.onClick.AddListener(Skip);
            // 揺らす前の位置を覚えておく(画面に入るたびに覚え直すと、ずれていくため)
            if (characterImage != null)
            {
                _imageBase = characterImage.rectTransform.anchoredPosition;
                _imageSize = characterImage.rectTransform.sizeDelta;
            }
            if (placeholderFigure != null) _placeholderBase = placeholderFigure.anchoredPosition;
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            if (advanceButton != null) advanceButton.onClick.RemoveListener(OnAdvance);
            if (skipButton != null) skipButton.onClick.RemoveListener(Skip);
        }

        protected override void OnScreenChanged(GameScreen screen, bool visible, bool changed)
        {
            if (!visible || !changed) return;
            ApplyCharacter();
            _finished = false;
            _line = -1;
            _reading = new ReadingRecord();
            ScheduleBlink(false);
            NextLine();
        }

        private void ApplyCharacter()
        {
            bool hasSprite = dialogue != null && dialogue.HasAnySprite && characterImage != null;
            if (characterImage != null) characterImage.enabled = hasSprite;
            if (placeholderFigure != null) placeholderFigure.gameObject.SetActive(!hasSprite);
            _figureRt = hasSprite ? characterImage.rectTransform : placeholderFigure;
            _figureBase = hasSprite ? ImageBase() : _placeholderBase;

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

        /// <summary>
        /// 大きさを反映した絵の位置。上の端の位置はそのままにして下へ伸ばす
        /// (下側は台詞の枠の後ろに隠れる)。プレイ中に大きさを変えてもすぐ反映される。
        /// </summary>
        private Vector2 ImageBase()
        {
            float scale = dialogue != null ? dialogue.characterScale : 1f;
            Vector2 offset = dialogue != null ? dialogue.characterOffset : Vector2.zero;
            var size = _imageSize * scale;
            if (characterImage != null) characterImage.rectTransform.sizeDelta = size;
            return _imageBase + new Vector2(0f, -(size.y - _imageSize.y) * 0.5f) + offset;
        }

        /// <summary>名前から表情を選ぶ。絵がない表情なら、絵のある最初の表情にする。</summary>
        private DialogueConfig.Expression ResolveExpression(string name)
        {
            if (dialogue == null) return null;
            var e = dialogue.FindExpression(name);
            if (e != null && e.sprite != null) return e;
            if (dialogue.expressions != null)
                foreach (var x in dialogue.expressions)
                    if (x != null && x.sprite != null) return x;
            return null;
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
            RecordLine();
            NextLine();
        }

        /// <summary>今の画面を読み終えて次へ進むまでの時間を記録する</summary>
        private void RecordLine()
        {
            if (_reading == null || _line < 0 || _length <= 0) return;
            _reading.seconds.Add(Time.unscaledTime - _lineStart);
            _reading.chars.Add(_length);
        }

        private void Skip()
        {
            if (_reading != null) _reading.skipped = true;
            Finish();
        }

        private void NextLine()
        {
            var script = dialogue != null ? dialogue.script : null;
            do
            {
                _line++;
            } while (script != null && _line < script.Count && (script[_line] == null || string.IsNullOrWhiteSpace(script[_line].text)));

            if (script == null || _line >= script.Count)
            {
                Finish();
                return;
            }

            var line = script[_line];
            _expr = ResolveExpression(line.expression);
            _motion = line.motion;
            _motionTime = 0f;
            _mouthOpen = false;
            _mouthTimer = 0f;
            _lineStart = Time.unscaledTime;

            if (bodyText != null)
            {
                bodyText.text = line.text;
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
            if (_reading != null) Events.RaiseReadingMeasured(_reading);
            Events.RequestIntroFinish();
        }

        private void ScheduleBlink(bool allowDouble)
        {
            if (dialogue == null) return;
            if (allowDouble && Random.value < dialogue.doubleBlinkChance)
            {
                _nextBlink = dialogue.blinkDuration + 0.12f; // すぐにもう1回
                return;
            }
            float a = Mathf.Max(0.3f, dialogue.blinkInterval.x);
            float b = Mathf.Max(a, dialogue.blinkInterval.y);
            _nextBlink = Random.Range(a, b);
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

            UpdateFace(dt);
            UpdateMotion(dt);
        }

        /// <summary>まばたきと口パクで、表示する絵を選ぶ。</summary>
        private void UpdateFace(float dt)
        {
            if (dialogue == null) return;

            // まばたき
            if (_blinkLeft > 0f)
            {
                _blinkLeft -= dt;
                if (_blinkLeft <= 0f) ScheduleBlink(true);
            }
            else
            {
                _nextBlink -= dt;
                if (_nextBlink <= 0f) _blinkLeft = dialogue.blinkDuration;
            }
            bool eyesClosed = _blinkLeft > 0f;

            // 口パク(文字が出ている間だけ)
            if (Typing)
            {
                _mouthTimer -= dt;
                if (_mouthTimer <= 0f)
                {
                    _mouthOpen = !_mouthOpen;
                    _mouthTimer = dialogue.mouthInterval;
                }
            }
            else _mouthOpen = false;

            if (_expr == null || characterImage == null || !characterImage.enabled) return;
            Sprite s = _expr.sprite;
            if (_mouthOpen && eyesClosed) s = _expr.talkBlink != null ? _expr.talkBlink : (_expr.talk != null ? _expr.talk : (_expr.blink != null ? _expr.blink : s));
            else if (_mouthOpen) s = _expr.talk != null ? _expr.talk : s;
            else if (eyesClosed) s = _expr.blink != null ? _expr.blink : s;
            if (characterImage.sprite != s) characterImage.sprite = s;
        }

        /// <summary>ふわふわ・話している間の弾み・台詞ごとの動きを合わせて動かす。</summary>
        private void UpdateMotion(float dt)
        {
            if (_figureRt == null) return;
            if (characterImage != null && _figureRt == characterImage.rectTransform) _figureBase = ImageBase();
            float t = Time.unscaledTime;
            _motionTime += dt;

            Vector2 offset = new Vector2(0f, Mathf.Sin(t * bobSpeed) * bobAmplitude);
            float squash = 1f + (Typing ? Mathf.Abs(Mathf.Sin(t * 14f)) * talkBounce : 0f);
            float scale = 1f;
            float angle = 0f;

            float m = _motionTime;
            switch (_motion)
            {
                case DialogueConfig.Motion.Jump:
                {
                    const float d = 0.5f;
                    if (m < d) { float p = m / d; offset.y += jumpHeight * 4f * p * (1f - p); }
                    break;
                }
                case DialogueConfig.Motion.Nod:
                {
                    const float d = 0.7f;
                    if (m < d) { float p = m / d; offset.y -= nodDepth * Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2f)) * (1f - p * 0.4f); }
                    break;
                }
                case DialogueConfig.Motion.Shake:
                {
                    const float d = 0.5f;
                    if (m < d) { float p = m / d; offset.x += shakeWidth * Mathf.Sin(m * 55f) * (1f - p); }
                    break;
                }
                case DialogueConfig.Motion.Pop:
                {
                    const float d = 0.5f;
                    if (m < d) { float p = m / d; scale += popScale * Mathf.Sin(p * Mathf.PI * 3f) * (1f - p); }
                    break;
                }
                case DialogueConfig.Motion.Tilt:
                {
                    const float d = 0.9f;
                    if (m < d) { float p = m / d; angle = tiltAngle * Mathf.Sin(p * Mathf.PI); }
                    break;
                }
            }

            float sx = scale * squash;
            float sy = scale * (2f - squash);
            // 足元を基準に大きさを変える(中心基準だと足が浮いたり沈んだりするため)
            float h = _figureRt.rect.height;
            offset.y += (sy - 1f) * h * 0.5f;

            _figureRt.anchoredPosition = _figureBase + offset;
            _figureRt.localScale = new Vector3(sx, sy, 1f);
            _figureRt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
