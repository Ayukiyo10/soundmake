using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 結果画面で「この曲は、いまの気持ちに合っていますか？」に星5段階で答えてもらう。
    /// ・曲をしばらく(unlockAfterSeconds)聴くまでは答えられない(聴かずに答えると判定の意味がないため)
    /// ・星にマウスを乗せると、その数まで星が仮につき、下に段階の言葉が出る
    /// ・答えは FitRated で知らせる(記録は SessionLogger、3つの値の表示は EmotionSummaryView)
    /// ・結果画面にいる間は答え直せる(最後の答えを使う)
    /// ・星の絵は UiArtConfig(Settings/UiArt.asset)。空ならプログラムで描いた星
    /// </summary>
    public sealed class FitRatingView : MonoBehaviour, IGameView
    {
        [Tooltip("左から 星1 〜 星5 のボタン")]
        [SerializeField] private Button[] buttons;
        [Tooltip("星の見た目(拡大・縮小させる部分)")]
        [SerializeField] private RectTransform[] starVisuals;
        [Tooltip("星の絵(UiArt に絵があるときだけ表示)")]
        [SerializeField] private Image[] starImages;
        [Tooltip("仮の星(絵がないとき)")]
        [SerializeField] private StarGraphic[] starShapes;
        [SerializeField] private TMP_Text questionText;
        [SerializeField] private TMP_Text thanksText;
        [SerializeField] private string question = "この曲は、いまのあなたの気持ちに合っていましたか？";
        [SerializeField] private string thanks = "ありがとう！";
        [Tooltip("星1〜5の意味(マウスを乗せたときと、選んだあとに下に出る)")]
        [SerializeField] private string[] levelLabels = { "まったく合わない", "あまり合わない", "どちらともいえない", "わりと合う", "とても合う" };
        [Tooltip("選んだあと、お礼の前に評価の言葉(「とても合う」など)も出す")]
        [SerializeField] private bool showLevelWithThanks = false;
        [Tooltip("星にマウスを乗せたときに評価の言葉を出す")]
        [SerializeField] private bool showLevelOnHover = true;
        [Tooltip("曲を何秒聴いたら答えられるようにするか")]
        [SerializeField] private float unlockAfterSeconds = 8f;
        [Tooltip("答えられるようになるまで出す案内")]
        [SerializeField] private string waitingText = "曲を聴いてから、答えてね";

        private const float PopDuration = 0.35f;
        private const float PopScale = 0.28f;
        private const float PopStagger = 0.06f;

        private GameEvents _events;
        private GameConfig _config;
        private int _selected;
        private int _hover;
        private bool _onResult;
        private bool _playing;
        private float _listened;
        private float[] _popAt;
        private bool Unlocked => _listened >= unlockAfterSeconds;
        private int Count => buttons != null ? buttons.Length : 0;

        public void Bind(GameEvents events, GameConfig config)
        {
            _events = events;
            _config = config;
            events.ScreenChanged += OnScreenChanged;
            events.SongPlaybackChanged += OnPlaybackChanged;
            _popAt = new float[Count];
            for (int i = 0; i < Count; i++)
            {
                int rating = i + 1;
                var b = buttons[i];
                if (b == null) continue;
                b.onClick.AddListener(() => Rate(rating));
                var trigger = b.GetComponent<EventTrigger>();
                if (trigger == null) trigger = b.gameObject.AddComponent<EventTrigger>();
                AddTrigger(trigger, EventTriggerType.PointerEnter, () => SetHover(rating));
                AddTrigger(trigger, EventTriggerType.PointerExit, () => { if (_hover == rating) SetHover(0); });
            }
            ResetView();
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.SongPlaybackChanged -= OnPlaybackChanged;
            if (buttons == null) return;
            foreach (var b in buttons)
            {
                if (b == null) continue;
                b.onClick.RemoveAllListeners();
                var trigger = b.GetComponent<EventTrigger>();
                if (trigger != null) trigger.triggers.Clear();
            }
        }

        private static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void OnScreenChanged(GameScreen screen)
        {
            _onResult = screen == GameScreen.Result;
            if (_onResult) ResetView();
        }

        private void OnPlaybackChanged(bool playing) => _playing = playing;

        private void Update()
        {
            if (_onResult && _playing && !Unlocked)
            {
                _listened += Time.unscaledDeltaTime;
                if (Unlocked) UpdateVisuals();
            }
            Animate();
        }

        private void SetHover(int rating)
        {
            if (!Unlocked) rating = 0;
            if (_hover == rating) return;
            _hover = rating;
            UpdateVisuals();
        }

        private void Rate(int rating)
        {
            if (!Unlocked) return;
            _selected = rating;
            _events.RaiseFitRated(rating);
            // ついた星を左から順に弾ませる
            float now = Time.unscaledTime;
            for (int i = 0; i < Count; i++) _popAt[i] = i < rating ? now + i * PopStagger : -10f;
            UpdateVisuals();
        }

        private void ResetView()
        {
            _selected = 0;
            _hover = 0;
            _listened = 0f;
            if (_popAt != null) for (int i = 0; i < _popAt.Length; i++) _popAt[i] = -10f;
            if (questionText != null) questionText.text = question;
            UpdateVisuals();
        }

        private string Label(int rating) =>
            levelLabels != null && rating >= 1 && rating <= levelLabels.Length ? levelLabels[rating - 1] : "";

        private void UpdateVisuals()
        {
            if (thanksText != null)
            {
                string text;
                if (!Unlocked) text = waitingText;
                else if (_hover > 0 && showLevelOnHover) text = Label(_hover);
                else if (_selected > 0) text = showLevelWithThanks ? Label(_selected) + "　" + thanks : thanks;
                else text = "";
                thanksText.text = text;
                thanksText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            }
            if (buttons == null || _config == null) return;

            UiArtConfig art = _config.uiArt;
            int lit = _hover > 0 ? _hover : _selected;
            bool previewing = _hover > 0 && _hover != _selected;
            Color accent = _config.accentColor;

            for (int i = 0; i < Count; i++)
            {
                if (buttons[i] != null) buttons[i].interactable = Unlocked;
                bool on = Unlocked && i < lit;
                float alpha = !Unlocked ? 0.35f : (on && previewing ? 0.75f : 1f);

                Sprite sprite = null;
                Color imageColor = Color.white;
                if (art != null)
                {
                    if (on && art.starOn != null) sprite = art.starOn;
                    else if (!on && art.starOff != null) sprite = art.starOff;
                    else if (!on && art.starOn != null) { sprite = art.starOn; imageColor.a = 0.22f; } // 「ついていない星」がなければ薄く
                    if (art.tintStars && on) imageColor = new Color(accent.r, accent.g, accent.b, imageColor.a);
                }
                bool useImage = sprite != null;

                var img = starImages != null && i < starImages.Length ? starImages[i] : null;
                if (img != null)
                {
                    img.enabled = useImage;
                    img.sprite = sprite;
                    imageColor.a *= alpha;
                    img.color = imageColor;
                }
                var shape = starShapes != null && i < starShapes.Length ? starShapes[i] : null;
                if (shape != null)
                {
                    shape.enabled = !useImage;
                    var c = on ? accent : new Color(1f, 1f, 1f, 0.18f);
                    c.a *= alpha;
                    shape.color = c;
                }
                var vis = starVisuals != null && i < starVisuals.Length ? starVisuals[i] : null;
                if (vis != null && art != null) vis.sizeDelta = new Vector2(art.starSize, art.starSize);
            }
        }

        /// <summary>マウスを乗せた星を少し大きく、選んだ瞬間は弾ませる。</summary>
        private void Animate()
        {
            if (starVisuals == null || _popAt == null) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < starVisuals.Length && i < _popAt.Length; i++)
            {
                var vis = starVisuals[i];
                if (vis == null) continue;
                float s = Unlocked && _hover == i + 1 ? 1.12f : 1f;
                float t = now - _popAt[i];
                if (t >= 0f && t < PopDuration) s += PopScale * Mathf.Sin(t / PopDuration * Mathf.PI);
                float cur = vis.localScale.x;
                float next = Mathf.Lerp(cur, s, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f));
                vis.localScale = new Vector3(next, next, 1f);
            }
        }
    }
}
