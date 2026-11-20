using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 「質問 n / 9」とプログレスバー。区切りごとに回答済みなら軸の色が付く。
    /// </summary>
    public sealed class ProgressView : MonoBehaviour, IGameView
    {
        [SerializeField] private TMP_Text counterText;
        [Tooltip("問題数ぶんの区切り")]
        [SerializeField] private RoundedRectGraphic[] segments;

        private GameConfig _config;
        private Color[] _answeredColors;
        private bool[] _answered;
        private int _current = -1;
        private int _total;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            _answeredColors = new Color[segments.Length];
            _answered = new bool[segments.Length];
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
            _current = -1;
            for (int i = 0; i < segments.Length; i++)
            {
                _answered[i] = false;
                segments[i].color = _config.inactiveColor;
            }
            _total = segments.Length;
            counterText.text = $"質問 0 / {_total}";
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.Title) ResetAll();
            if (screen == GameScreen.Composing || screen == GameScreen.Result)
            {
                _current = -1;
                counterText.text = $"回答完了  {_total} / {_total}";
            }
        }

        private void OnQuestionPresented(QuestionContext ctx)
        {
            _current = ctx.Index;
            _total = ctx.Total;
            counterText.text = $"質問 <size=130%>{ctx.Index + 1}</size> / {ctx.Total}";
        }

        private void OnAnswerConfirmed(AnswerRecord r)
        {
            if (r.QuestionIndex < 0 || r.QuestionIndex >= segments.Length) return;
            _answered[r.QuestionIndex] = true;
            _answeredColors[r.QuestionIndex] = _config.GetAxisColor(r.Axis);
        }

        private void Update()
        {
            if (_config == null) return;
            float k = 1f - Mathf.Exp(-_config.colorLerpSpeed * Time.unscaledDeltaTime);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _config.currentPulseSpeed * Mathf.PI);
            for (int i = 0; i < segments.Length; i++)
            {
                Color target;
                if (_answered[i]) target = _answeredColors[i];
                else if (i == _current) target = Color.Lerp(_config.inactiveColor, _config.accentColor, 0.35f + 0.35f * pulse);
                else target = _config.inactiveColor;
                segments[i].color = Color.Lerp(segments[i].color, target, k);
            }
        }
    }
}
