using System.Collections.Generic;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using UnityEngine;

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

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            _noteBaseY = note != null ? note.anchoredPosition.y : 0f;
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
            _colors.Add(_config.GetAnswerColor(r.Axis, r.Value));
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

            if (note == null) return;
            var barRt = bar.rectTransform;
            float width = barRt.rect.width;
            float x = barRt.anchoredPosition.x - barRt.rect.width * barRt.pivot.x + width * _fill + noteOffsetX;

            // ふわふわ上下に揺れる+回答時に跳ねる
            _bounce = Mathf.MoveTowards(_bounce, 0f, dt / Mathf.Max(0.01f, _config.noteBounceDuration));
            float bob = Mathf.Sin(Time.unscaledTime * _config.noteBobSpeed) * _config.noteBobAmplitude;
            float jump = Mathf.Sin(_bounce * Mathf.PI) * _config.noteBounceHeight;
            note.anchoredPosition = new Vector2(x, _noteBaseY + bob + jump);
        }
    }
}
