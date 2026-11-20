using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 結果画面。推定した感情は見せず、曲だけを届ける。
    /// ・「曲を聴く」:イントロのあと本編をループ再生。「停止」で小節の終わりに締めくくる(もう一度押すとすぐ止まる)
    /// ・スマホで受け取るためのQRコードは QrCodeView が自動で出す
    /// </summary>
    public sealed class ResultView : ScreenView
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text detailText;
        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text playLabel;
        [SerializeField] private Button restartButton;
        [SerializeField] private string titleMessage = "あなただけの曲ができました";
        [SerializeField] private string playText = "▶  曲を聴く";
        [SerializeField] private string stopText = "■  停止";
        [SerializeField] private string readyMessage = "ボタンを押して、聴いてみてください";
        [SerializeField] private string playingMessage = "♪";

        private bool _playing;

        public override void Bind(GameEvents events, GameConfig config)
        {
            base.Bind(events, config);
            restartButton.onClick.AddListener(OnRestartClicked);
            if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
            events.SongPlaybackChanged += OnPlaybackChanged;
            UpdateLabels();
        }

        public override void Unbind(GameEvents events)
        {
            base.Unbind(events);
            if (restartButton != null) restartButton.onClick.RemoveListener(OnRestartClicked);
            if (playButton != null) playButton.onClick.RemoveListener(OnPlayClicked);
            events.SongPlaybackChanged -= OnPlaybackChanged;
        }

        protected override void OnScreenChanged(GameScreen screen, bool visible, bool changed)
        {
            if (!visible || !changed) return;
            titleText.text = titleMessage;
            UpdateLabels();
        }

        private void OnPlayClicked()
        {
            if (_playing) Events.RequestSongStop();
            else Events.RequestSongPlay();
        }

        private void OnPlaybackChanged(bool playing)
        {
            _playing = playing;
            UpdateLabels();
        }

        private void UpdateLabels()
        {
            if (playLabel != null) playLabel.text = _playing ? stopText : playText;
            if (detailText != null) detailText.text = _playing ? playingMessage : readyMessage;
        }

        private void OnRestartClicked()
        {
            Events.RequestRestart();
        }
    }
}
