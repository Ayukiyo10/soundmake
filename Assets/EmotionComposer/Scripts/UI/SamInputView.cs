using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 質問画面。お題文と9段階の選択肢を表示し、決定ボタンで回答を送る。
    /// </summary>
    public sealed class SamInputView : ScreenView
    {
        [SerializeField] private TMP_Text axisText;
        [SerializeField] private TMP_Text questionText;
        [SerializeField] private TMP_Text lowLabel;
        [SerializeField] private TMP_Text highLabel;
        [Tooltip("回答値1〜9の順に並べる")]
        [SerializeField] private SamSlotView[] slots;
        [SerializeField] private Button confirmButton;
        [SerializeField] private CanvasGroup confirmGroup;
        [Tooltip("お題文のフェードインに使う")]
        [SerializeField] private CanvasGroup questionGroup;
        [Tooltip("決定ボタンが押せないときの不透明度")]
        [SerializeField, Range(0f, 1f)] private float disabledConfirmAlpha = 0.35f;

        private int _selected;
        private bool _locked;
        private SamAxis _axis;

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            events.QuestionPresented += OnQuestionPresented;
            foreach (var s in slots) s.Initialize(config, OnSlotClicked);
            confirmButton.onClick.AddListener(OnConfirmClicked);
            SetSelected(0);
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            events.QuestionPresented -= OnQuestionPresented;
            if (confirmButton != null) confirmButton.onClick.RemoveListener(OnConfirmClicked);
        }

        private void OnQuestionPresented(QuestionContext ctx)
        {
            _locked = false;
            _axis = ctx.Axis;
            Color axisColor = Config.GetAxisColor(_axis);
            var info = ctx.AxisInfo;

            // 軸名やラベルは任意(シンプルなレイアウトでは使わない)
            if (axisText != null)
            {
                string axisName = info != null ? info.displayName : _axis.ToString();
                axisText.text = axisName;
                axisText.color = axisColor;
            }
            questionText.text = ctx.Entry.text;
            if (lowLabel != null) lowLabel.text = info != null ? info.lowLabel : "";
            if (highLabel != null) highLabel.text = info != null ? info.highLabel : "";

            foreach (var s in slots) { s.SetAxis(_axis, axisColor); s.SetLocked(false); }
            SetSelected(0);

            if (questionGroup != null) questionGroup.alpha = 0f; // Updateでフェードイン
        }

        private void OnSlotClicked(int value)
        {
            if (!IsVisible || _locked) return;
            SetSelected(value);
            var slot = FindSlot(value);
            if (slot != null)
            {
                slot.Pop(Config.selectPopVelocity);
                Events.RaiseSelectionEffect(new SelectionFx(_axis, value, slot.WorldPosition, false));
            }
        }

        private SamSlotView FindSlot(int value)
        {
            foreach (var s in slots) if (s.Value == value) return s;
            return null;
        }

        private void SetSelected(int value)
        {
            _selected = value;
            foreach (var s in slots) s.SetSelected(s.Value == value);

            bool canConfirm = value > 0;
            confirmButton.interactable = canConfirm;
            if (confirmGroup != null) confirmGroup.alpha = canConfirm ? 1f : disabledConfirmAlpha;

            Events?.RaiseSelectionChanged(_axis, value);
        }

        private void OnConfirmClicked()
        {
            if (_selected <= 0) return;
            var slot = FindSlot(_selected);
            if (slot != null)
            {
                slot.Pop(Config.confirmPopVelocity);
                Events.RaiseSelectionEffect(new SelectionFx(_axis, _selected, slot.WorldPosition, true));
            }
            // 次の問題が出るまで(演出の間)決定ボタンもイラストも押せないようにする
            confirmButton.interactable = false;
            _locked = true;
            foreach (var s in slots) s.SetLocked(true);
            Events.RequestConfirm(_selected);
        }

        protected override void Update()
        {
            base.Update();
            if (questionGroup != null && Config != null && questionGroup.alpha < 1f)
            {
                float speed = 1f / Mathf.Max(0.01f, Config.screenFadeDuration);
                questionGroup.alpha = Mathf.MoveTowards(questionGroup.alpha, 1f, speed * Time.unscaledDeltaTime);
            }
        }
    }
}
