using System.Collections.Generic;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 画面上部の「音符バー」。回答するたびにバーが伸び、
    /// 伸びた部分はその回答に応じた色になる。音符はバーの先端を進む。
    /// </summary>
    public sealed class NoteProgressView : MonoBehaviour, IGameView
    {
        [SerializeField] private NoteBarGraphic bar;
        [Tooltip("バーの先端を進む音符")]
        [SerializeField] private RectTransform note;
        [Tooltip("音符の横位置のずれ(先端からのオフセット)")]
        [SerializeField] private float noteOffsetX = 0f;

        private GameConfig _config;
        private readonly List<Color> _colors = new List<Color>(16);
        private int _total = 1;
        private float _fill;
        private float _fillVelocity;
        private float _targetFill;
        private float _noteBaseY;
        private float _bounce; // 回答時に音符が跳ねる量(1→0)

        // 見た目(UiArt の「進捗の音符バー」から毎フレーム反映。プレイ中に Inspector で変えてもすぐ変わる)
        private TMP_Text _noteText;
        private Image _noteImage;
        private Graphic _trackGraphic;
        private Image _trackImage;
        private Color _lastAnswerColor = Color.white;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            _noteBaseY = note != null ? note.anchoredPosition.y : 0f;
            PrepareArt();
            events.ScreenChanged += OnScreenChanged;
            events.QuestionPresented += OnQuestionPresented;
            events.AnswerConfirmed += OnAnswerConfirmed;
            ResetAll();
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.QuestionPresented -= OnQuestionPresented;
            events.AnswerConfirmed -= OnAnswerConfirmed;
        }

        private void ResetAll()
        {
            _colors.Clear();
            _fill = _targetFill = _fillVelocity = 0f;
            _bounce = 0f;
            _lastAnswerColor = Color.white;
            bar.SetColors(_colors);
            bar.SetFill(0f);
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.Title) ResetAll();
        }

        private void OnQuestionPresented(QuestionContext ctx)
        {
            if (ctx.Total != _total)
            {
                _total = Mathf.Max(1, ctx.Total);
                bar.SetSegmentCount(_total);
            }
        }

        private void OnAnswerConfirmed(AnswerRecord r)
        {
            _lastAnswerColor = _config.GetAnswerColor(r.Axis, r.Value);
            _colors.Add(_lastAnswerColor);
            bar.SetColors(_colors);
            _targetFill = Mathf.Clamp01(_colors.Count / (float)_total);
            _bounce = 1f;
        }

        private void Update()
        {
            if (_config == null) return;
            float dt = Time.unscaledDeltaTime;
            _fill = Mathf.SmoothDamp(_fill, _targetFill, ref _fillVelocity, _config.noteBarSmoothTime, Mathf.Infinity, dt);
            bar.SetFill(_fill);
            ApplyArt();

            if (note == null) return;
            var barRt = bar.rectTransform;
            float width = barRt.rect.width;
            Vector2 offset = _config.uiArt != null ? _config.uiArt.noteOffset : Vector2.zero;
            float x = barRt.anchoredPosition.x - barRt.rect.width * barRt.pivot.x + width * _fill + noteOffsetX + offset.x;

            // ふわふわ上下に揺れる+回答時に跳ねる
            _bounce = Mathf.MoveTowards(_bounce, 0f, dt / Mathf.Max(0.01f, _config.noteBounceDuration));
            float bob = Mathf.Sin(Time.unscaledTime * _config.noteBobSpeed) * _config.noteBobAmplitude;
            float jump = Mathf.Sin(_bounce * Mathf.PI) * _config.noteBounceHeight;
            note.anchoredPosition = new Vector2(x, _noteBaseY + offset.y + bob + jump);
        }

        /// <summary>音符の絵・下地の絵を出すための Image を用意する(シーンを作り直さなくても使えるよう、なければここで作る)</summary>
        private void PrepareArt()
        {
            if (note != null)
            {
                _noteText = note.GetComponent<TMP_Text>();
                var t = note.Find("NoteImage");
                if (t == null)
                {
                    var go = new GameObject("NoteImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = note.gameObject.layer;
                    t = go.transform;
                    t.SetParent(note, false);
                    var rt = (RectTransform)t;
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
                _noteImage = t.GetComponent<Image>();
                _noteImage.raycastTarget = false;
                _noteImage.preserveAspect = true;
            }

            var track = transform.Find("Track");
            if (track != null)
            {
                _trackGraphic = track.GetComponent<Graphic>();
                var ti = transform.Find("TrackImage");
                if (ti == null)
                {
                    var go = new GameObject("TrackImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = track.gameObject.layer;
                    ti = go.transform;
                    ti.SetParent(transform, false);
                    ti.SetSiblingIndex(track.GetSiblingIndex() + 1);
                    var src = (RectTransform)track;
                    var rt = (RectTransform)ti;
                    rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
                    rt.anchoredPosition = src.anchoredPosition; rt.sizeDelta = src.sizeDelta;
                }
                _trackImage = ti.GetComponent<Image>();
                _trackImage.raycastTarget = false;
            }
            ApplyArt();
        }

        private void ApplyArt()
        {
            var art = _config != null ? _config.uiArt : null;
            if (art == null) return;

            // 音符
            if (note != null)
            {
                Color c = art.noteColorMode == NoteColorMode.LatestAnswer && _colors.Count > 0 ? _lastAnswerColor : art.noteColor;
                float size = art.noteSize;
                if (!Mathf.Approximately(note.sizeDelta.x, size) || !Mathf.Approximately(note.sizeDelta.y, size))
                    note.sizeDelta = new Vector2(size, size);
                bool useSprite = art.noteSprite != null && _noteImage != null;
                if (_noteImage != null)
                {
                    _noteImage.enabled = useSprite;
                    if (useSprite)
                    {
                        if (_noteImage.sprite != art.noteSprite) _noteImage.sprite = art.noteSprite;
                        _noteImage.color = art.tintNoteSprite ? c : new Color(1f, 1f, 1f, c.a);
                    }
                }
                if (_noteText != null)
                {
                    _noteText.enabled = !useSprite;
                    string glyph = string.IsNullOrEmpty(art.noteGlyph) ? "♪" : art.noteGlyph;
                    if (_noteText.text != glyph) _noteText.text = glyph;
                    _noteText.fontSize = size * 0.8f;
                    _noteText.color = c;
                }
            }

            // 下地
            bool trackSprite = art.trackSprite != null && _trackImage != null;
            if (_trackImage != null)
            {
                _trackImage.enabled = trackSprite;
                if (trackSprite)
                {
                    if (_trackImage.sprite != art.trackSprite)
                    {
                        _trackImage.sprite = art.trackSprite;
                        _trackImage.type = art.trackSprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                    }
                    _trackImage.color = art.trackColor;
                }
            }
            if (_trackGraphic != null)
            {
                _trackGraphic.enabled = !trackSprite;
                _trackGraphic.color = art.trackColor;
            }

            // たまった部分
            if (bar.color != art.fillTint) bar.color = art.fillTint;
        }
    }
}
