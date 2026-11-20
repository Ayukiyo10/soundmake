using EmotionComposer.Core;
using EmotionComposer.Data;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>タイトル画面。スタートボタンで開始を要求する。</summary>
    public sealed class TitleView : ScreenView
    {
        [SerializeField] private Button startButton;

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            startButton.onClick.AddListener(OnStartClicked);
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            if (startButton != null) startButton.onClick.RemoveListener(OnStartClicked);
        }

        private void OnStartClicked() => Events.RequestStart();
    }
}
