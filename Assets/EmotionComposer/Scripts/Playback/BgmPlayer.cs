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
                case GameScreen.Intro: return _config.introBgm != null ? _config.introBgm : _config.titleBgm;
                default: return null;
            }
        }

        private void Switch(GameScreen screen, bool instant)
        {
            if (sourceA == null || sourceB == null) return;
            AudioClip clip = ClipFor(screen);

            // 同じ曲が流れているなら、そのまま続ける
            if (clip != null && _current != null && _current.clip == clip && _current.isPlaying)
            {
                SetTarget(_current, Volume);
                return;
            }

            // 今の曲はフェードアウト
            if (_current != null) SetTarget(_current, 0f);
            if (clip == null)
            {
                _current = null;
                return;
            }

            // もう一方で新しい曲を最初から流してフェードイン
            var next = _current == sourceA ? sourceB : sourceA;
            next.clip = clip;
            next.volume = instant ? Volume : 0f;
            next.Play();
            SetTarget(next, Volume);
            _current = next;
        }

        private float Volume => _config != null ? _config.bgmVolume : 0.6f;

        private void SetTarget(AudioSource s, float v)
        {
            if (s == sourceA) _targetA = v;
            else _targetB = v;
        }

        private void Update()
        {
            float fade = _config != null ? Mathf.Max(0.01f, _config.bgmFadeSeconds) : 1f;
            float step = Time.unscaledDeltaTime * Mathf.Max(Volume, 0.01f) / fade;
            // 鳴らしている曲の音量は、設定を変えたらすぐ反映する
            if (_current == sourceA) _targetA = Volume;
            if (_current == sourceB) _targetB = Volume;
            Move(sourceA, _targetA, step);
            Move(sourceB, _targetB, step);
        }

        private static void Move(AudioSource s, float target, float step)
        {
            if (s == null) return;
            s.volume = Mathf.MoveTowards(s.volume, target, step);
            if (target <= 0f && s.volume <= 0f && s.isPlaying) s.Stop();
        }
    }
}
