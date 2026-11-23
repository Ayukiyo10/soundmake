using EmotionComposer.Core;
using EmotionComposer.Data;
using UnityEngine;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 画面(パネル)の基底クラス。指定した画面のときだけフェードインして表示する。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class ScreenView : MonoBehaviour, IGameView
    {
        [Tooltip("どの画面で表示するか(複数選択可)")]
        [SerializeField] private GameScreen visibleOn = GameScreen.Title;
        /// <summary>この画面が表示される場面</summary>
        public GameScreen VisibleOn => visibleOn;

        protected GameEvents Events { get; private set; }
        protected GameConfig Config { get; private set; }
        protected bool IsVisible { get; private set; }

        private CanvasGroup _group;
        private float _targetAlpha;

        public virtual void Bind(GameEvents events, GameConfig config)
        {
            Events = events;
            Config = config;
            _group = GetComponent<CanvasGroup>();
            events.ScreenChanged += HandleScreenChanged;
            ApplyVisible(false, true);
        }

        public virtual void Unbind(GameEvents events)
        {
            events.ScreenChanged -= HandleScreenChanged;
        }

        private void HandleScreenChanged(GameScreen screen)
        {
            bool visible = (visibleOn & screen) != 0;
            bool changed = visible != IsVisible;
            ApplyVisible(visible, false);
            OnScreenChanged(screen, visible, changed);
        }

        private void ApplyVisible(bool visible, bool immediate)
        {
            IsVisible = visible;
            _targetAlpha = visible ? 1f : 0f;
            _group.interactable = visible;
            _group.blocksRaycasts = visible;
            if (immediate) _group.alpha = _targetAlpha;
        }

        /// <summary>画面が切り替わったときに呼ばれる。changed は表示状態が変わったかどうか。</summary>
        protected virtual void OnScreenChanged(GameScreen screen, bool visible, bool changed) { }

        protected virtual void Update()
        {
            if (_group == null || Config == null) return;
            float speed = 1f / Mathf.Max(0.01f, Config.screenFadeDuration);
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, speed * Time.unscaledDeltaTime);
        }
    }
}
