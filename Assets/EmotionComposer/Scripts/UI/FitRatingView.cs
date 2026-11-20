using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 結果画面で「この曲は、いまの気持ちに合っていますか？」に5段階で答えてもらう。
    /// ・曲をしばらく(unlockAfterSeconds)聴くまでは答えられない(聴かずに答えると判定の意味がないため)
    /// ・答えは FitRated で知らせる(記録は SessionLogger、3つの値の表示は EmotionSummaryView)
    /// ・結果画面にいる間は答え直せる(最後の答えを使う)
    /// </summary>
    public sealed class FitRatingView : MonoBehaviour, IGameView
    {
        [Tooltip("左から 1=まったく合わない 〜 5=とても合う")]
        [SerializeField] private Button[] buttons;
        [SerializeField] private TMP_Text questionText;
        [SerializeField] private TMP_Text thanksText;
        [SerializeField] private string question = "この曲は、いまのあなたの気持ちに合っていましたか？";
        [SerializeField] private string thanks = "ありがとう！";
        [Tooltip("曲を何秒聴いたら答えられるようにするか")]
        [SerializeField] private float unlockAfterSeconds = 8f;
        [Tooltip("答えられるようになるまで出す案内")]
        [SerializeField] private string waitingText = "曲を聴いてから、答えてね";

        private GameEvents _events;
        private GameConfig _config;
        private int _selected;
        private bool _onResult;
        private bool _playing;
        private float _listened;
        private bool Unlocked => _listened >= unlockAfterSeconds;

        public void Bind(GameEvents events, GameConfig config)
        {
            _events = events;
            _config = config;
            events.ScreenChanged += OnScreenChanged;
            events.SongPlaybackChanged += OnPlaybackChanged;
            if (buttons != null)
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    int rating = i + 1;
                    if (buttons[i] != null) buttons[i].onClick.AddListener(() => Rate(rating));
                }
            }
            ResetView();
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.SongPlaybackChanged -= OnPlaybackChanged;
            if (buttons == null) return;
            foreach (var b in buttons) if (b != null) b.onClick.RemoveAllListeners();
        }

        private void OnScreenChanged(GameScreen screen)
        {
            _onResult = screen == GameScreen.Result;
            if (_onResult) ResetView();
        }

        private void OnPlaybackChanged(bool playing) => _playing = playing;

        private void Update()
        {
            if (!_onResult || !_playing || Unlocked) return;
            _listened += Time.unscaledDeltaTime;
            if (Unlocked) UpdateVisuals();
        }

        private void Rate(int rating)
        {
            if (!Unlocked) return;
            _selected = rating;
            _events.RaiseFitRated(rating);
            UpdateVisuals();
        }

        private void ResetView()
        {
            _selected = 0;
            _listened = 0f;
            if (questionText != null) questionText.text = question;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (thanksText != null)
            {
                // 答える前は案内、答えたらお礼
                thanksText.text = _selected > 0 ? thanks : (Unlocked ? "" : waitingText);
                thanksText.gameObject.SetActive(!string.IsNullOrEmpty(thanksText.text));
            }
            if (buttons == null || _config == null) return;
            var dark = new Color(0.08f, 0.09f, 0.16f);
            var normal = new Color(1f, 1f, 1f, 0.12f);
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b == null) continue;
                bool on = _selected == i + 1;
                b.interactable = Unlocked;
                if (b.targetGraphic != null) b.targetGraphic.color = on ? _config.accentColor : normal;
                var label = b.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    var lc = on ? dark : _config.textColor;
                    if (!Unlocked) lc.a *= 0.35f; // まだ答えられない間は薄く
                    label.color = lc;
                }
            }
        }
    }
}
