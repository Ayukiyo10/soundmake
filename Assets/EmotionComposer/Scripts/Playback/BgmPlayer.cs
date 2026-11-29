using EmotionComposer.Core;
using EmotionComposer.Data;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// タイトルと会話の画面だけで BGM を流す(質問に進むとフェードアウトする)。
    /// ・タイトルと会話で同じ曲なら、画面が変わっても途切れずに流れ続ける
    /// ・違う曲なら、フェードで切り替える
    /// ・曲は GameConfig の titleBgm / introBgm。Assets/EmotionComposer/Audio に
    ///   bgm_title.(wav/mp3/ogg) / bgm_intro.(…) を置くと自動で割り当てられる
    /// </summary>
    public sealed class BgmPlayer : MonoBehaviour, IGameView
    {
        [Tooltip("2つの AudioSource を交互に使ってフェードで切り替える")]
        [SerializeField] private AudioSource sourceA;
        [SerializeField] private AudioSource sourceB;

        private GameConfig _config;
        private AudioSource _current;
        private float _targetA, _targetB;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            events.ScreenChanged += OnScreenChanged;
            foreach (var s in new[] { sourceA, sourceB })
            {
                if (s == null) continue;
                s.playOnAwake = false;
                s.loop = true;
                s.volume = 0f;
                s.spatialBlend = 0f;
            }
            Switch(GameScreen.Title, true);
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
        }

        private void OnScreenChanged(GameScreen screen) => Switch(screen, false);

        private AudioClip ClipFor(GameScreen screen)
        {
            if (_config == null) return null;
            switch (screen)
            {
                case GameScreen.Title: return _config.titleBgm;
                case GameScreen.Intro:
                    if (_config.bgmContinueIntoIntro) return _config.titleBgm;
                    return _config.introBgm != null ? _config.introBgm : _config.titleBgm;
                default: return null;
            }
        }

        // 曲を変えるときは「今の曲が消えきる → 少し間 → 次の曲が入ってくる」の順にする
        private AudioClip _pendingClip;
        private float _gapTimer = -1f;

        private void Switch(GameScreen screen, bool instant)
        {
            if (sourceA == null || sourceB == null) return;
            AudioClip clip = ClipFor(screen);

            // 同じ曲が流れているなら、そのまま続ける
            if (clip != null && _current != null && _current.clip == clip && _current.isPlaying)
            {
                _pendingClip = null;
                SetTarget(_current, Volume);
                return;
            }

            if (instant || _current == null || !_current.isPlaying)
            {
                if (_current != null) { _current.Stop(); SetTarget(_current, 0f); }
                _current = null;
                _pendingClip = null;
                if (clip != null) StartClip(clip, instant);
                return;
            }

            // 今の曲を消していき、消えきったら次の曲を始める(Update で)
            SetTarget(_current, 0f);
            _pendingClip = clip; // null なら消えるだけ
            _gapTimer = -1f;
        }

        private void StartClip(AudioClip clip, bool instant)
        {
            var next = _current == sourceA ? sourceB : sourceA;
            next.clip = clip;
            next.volume = instant ? VolumeFor(clip) : 0f;
            next.time = 0f;
            next.Play();
            SetTarget(next, VolumeFor(clip));
            _current = next;
        }

        private float Volume => VolumeFor(_current != null ? _current.clip : null);
        private float VolumeFor(AudioClip clip) => _config != null ? _config.BgmVolumeFor(clip) : 0.6f;

        private void SetTarget(AudioSource s, float v)
        {
            if (s == sourceA) _targetA = v;
            else _targetB = v;
        }

        private void Update()
        {
            if (sourceA == null || sourceB == null) return;
            float fadeOut = _config != null ? Mathf.Max(0.01f, _config.bgmFadeSeconds) : 1f;
            float fadeIn = _config != null ? Mathf.Max(0.01f, _config.bgmFadeInSeconds) : 1f;
            float v = Mathf.Max(_config != null ? _config.bgmVolume : 0.6f, 0.01f);
            float dt = Time.unscaledDeltaTime;

            // 鳴らしている曲は目標の音量へ(消している途中なら 0 へ)
            bool fadingOut = _pendingClip != null || (_current != null && (_current == sourceA ? _targetA : _targetB) <= 0f);
            if (_current != null && !fadingOut) SetTarget(_current, Volume);
            Move(sourceA, _targetA, dt * v / (_targetA > sourceA.volume ? fadeIn : fadeOut));
            Move(sourceB, _targetB, dt * v / (_targetB > sourceB.volume ? fadeIn : fadeOut));

            // 前の曲が消えきったら、少し間をおいて次の曲を始める
            if (_pendingClip != null && (_current == null || !_current.isPlaying || _current.volume <= 0f))
            {
                if (_gapTimer < 0f) _gapTimer = _config != null ? _config.bgmGapSeconds : 0.2f;
                _gapTimer -= dt;
                if (_gapTimer <= 0f)
                {
                    if (_current != null) _current.Stop();
                    var clip = _pendingClip;
                    _pendingClip = null;
                    _gapTimer = -1f;
                    StartClip(clip, false);
                }
            }
            else if (_pendingClip == null && _current != null && !_current.isPlaying && (_current == sourceA ? _targetA : _targetB) <= 0f)
            {
                _current = null;
            }
        }

        private static void Move(AudioSource s, float target, float step)
        {
            if (s == null) return;
            s.volume = Mathf.MoveTowards(s.volume, target, step);
            if (target <= 0f && s.volume <= 0f && s.isPlaying) s.Stop();
        }
    }
}
