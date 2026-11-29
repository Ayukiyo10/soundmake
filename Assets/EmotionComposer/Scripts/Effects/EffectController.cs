using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using UnityEngine;

namespace EmotionComposer.Effects
{
    /// <summary>
    /// 回答を選ぶとき・決めるときの演出。
    /// ・波紋(UIの輪)、粒(Particle System)、画面のゆれ、効果音
    /// ・回答値(その問題の軸)と推定中の感情(ほかの軸)で見た目を変える
    ///   Valence→色相 / Arousal→粒の数・速さ・ゆれ / Dominance→粒や波紋の大きさと重さ
    /// ・選択中は控えめ、決定時は派手に
    /// </summary>
    public sealed class EffectController : MonoBehaviour, IGameView
    {
        [SerializeField] private EffectConfig effectConfig;
        [Tooltip("ゆらす対象(画面とHUDの親)")]
        [SerializeField] private RectTransform shakeRoot;
        [Tooltip("波紋に使う輪(使い回す)")]
        [SerializeField] private CircleGraphic[] ripplePool;
        [SerializeField] private ParticleSystem particles;
        [Tooltip("効果音を鳴らすもの(ISfxPlayer を実装したコンポーネント)")]
        [SerializeField] private MonoBehaviour sfxPlayer;
        [Tooltip("粒をUIより手前に出すためのずらし(ワールド単位、カメラ方向)")]
        [SerializeField] private float particleDepthOffset = 0.5f;

        private struct Ripple
        {
            public float time, duration, radius, thickness, alpha;
            public Color color;
            public bool active;
        }

        private Ripple[] _ripples;
        private int _nextRipple;
        private ISfxPlayer _sfx;
        private EmotionState _state = EmotionState.Neutral(0.5f);
        private float _shakeTime, _shakeDuration, _shakeAmp;
        private Vector2 _shakeSeed;

        private GameConfig _gameConfig;

        private static Color Pick(EffectColorMode mode, Color mood, Color answer, Color fixedColor)
        {
            switch (mode)
            {
                case EffectColorMode.AnswerColor: return answer;
                case EffectColorMode.Fixed: return fixedColor;
                default: return mood;
            }
        }

        public void Bind(GameEvents events, GameConfig config)
        {
            _gameConfig = config;
            events.SelectionEffect += OnSelectionEffect;
            events.EmotionUpdated += OnEmotionUpdated;
            _sfx = sfxPlayer as ISfxPlayer;
            _ripples = new Ripple[ripplePool != null ? ripplePool.Length : 0];
            for (int i = 0; i < _ripples.Length; i++) ripplePool[i].gameObject.SetActive(false);
            ConfigureParticles();
        }

        public void Unbind(GameEvents events)
        {
            events.SelectionEffect -= OnSelectionEffect;
            events.EmotionUpdated -= OnEmotionUpdated;
        }

        private void OnEmotionUpdated(EmotionState s) => _state = s;

        /// <summary>粒の基本設定(放出はスクリプトから Emit で行う)</summary>
        private void ConfigureParticles()
        {
            if (particles == null) return;
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.startSpeed = 0f;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            // だんだん薄く・小さく
            var col = particles.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));

            // 空気抵抗で勢いよく飛び出してふわっと止まる
            var limit = particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 2.5f;

            particles.Play();
        }

        private void OnSelectionEffect(SelectionFx fx)
        {
            if (effectConfig == null) return;
            var c = effectConfig;

            // その問題の軸は回答値、ほかの軸は推定中の値を使う
            float answer = EmotionMath.NormalizeAnswer(fx.Value);
            float v = fx.Axis == SamAxis.Valence ? answer : _state.Valence;
            float a = fx.Axis == SamAxis.Arousal ? answer : _state.Arousal;
            float d = fx.Axis == SamAxis.Dominance ? answer : _state.Dominance;
            float a01 = (a + 1f) * 0.5f, d01 = (d + 1f) * 0.5f;
            Color mood = c.MoodColor(v, a);
            Color answerColor = _gameConfig != null ? _gameConfig.GetAnswerColor(fx.Axis, fx.Value) : mood;
            Color rippleColor = Pick(c.rippleColorMode, mood, answerColor, c.rippleColor);
            Color color = Pick(c.particleColorMode, mood, answerColor, c.particleColor);

            // 波紋
            float rippleScale = fx.Confirmed ? c.confirmRippleScale : 1f;
            SpawnRipple(fx.WorldPosition, rippleColor,
                EffectConfig.Lerp(c.rippleRadius, d01) * rippleScale,
                EffectConfig.Lerp(c.rippleThickness, d01) * rippleScale,
                fx.Confirmed ? c.confirmRippleDuration : c.selectRippleDuration,
                fx.Confirmed ? c.confirmRippleAlpha : c.selectRippleAlpha);

            // 粒
            int count = Mathf.RoundToInt(EffectConfig.Lerp(fx.Confirmed ? c.confirmParticleCount : c.selectParticleCount, a01));
            EmitParticles(fx.WorldPosition, color, count,
                EffectConfig.Lerp(c.particleSpeed, a01) * (fx.Confirmed ? 1f : 0.6f),
                EffectConfig.Lerp(c.particleSize, d01) * (fx.Confirmed ? c.confirmSizeScale : 1f),
                EffectConfig.Lerp(c.particleGravity, d01),
                EffectConfig.Lerp(c.particleLifetime, d01));

            // 画面のゆれ(決定時が主。選択時はごくわずか)
            float amp = EffectConfig.Lerp(c.shakeAmplitude, a01) * (fx.Confirmed ? 1f : c.selectShakeScale);
            if (amp > 0.01f) StartShake(amp, c.shakeDuration);

            // 効果音(今の曲のキーの音。選択は1音、決定は分散和音)
            if (_sfx != null)
            {
                int degree = fx.Value - 1; // 回答値が高いほど高い音
                bool strong = d > 0f;
                if (fx.Confirmed)
                    _sfx.PlayChime(degree, Mathf.Max(1, c.confirmArpNotes), EffectConfig.Lerp(c.confirmSfxVelocity, a01), strong, c.confirmArpSpacing);
                else
                    _sfx.PlayChime(degree, 1, c.selectSfxVelocity, strong, 0f);
            }
        }

        // ------------------------------------------------------------------
        // 波紋
        // ------------------------------------------------------------------

        private void SpawnRipple(Vector3 worldPos, Color color, float radius, float thickness, float duration, float alpha)
        {
            if (_ripples == null || _ripples.Length == 0) return;
            int i = _nextRipple;
            _nextRipple = (_nextRipple + 1) % _ripples.Length;
            _ripples[i] = new Ripple
            {
                time = 0f, duration = Mathf.Max(0.05f, duration), radius = radius, thickness = thickness,
                alpha = alpha, color = color, active = true,
            };
            var g = ripplePool[i];
            g.rectTransform.position = worldPos;
            g.rectTransform.sizeDelta = Vector2.zero;
            g.gameObject.SetActive(true);
        }

        private void UpdateRipples(float dt)
        {
            if (_ripples == null) return;
            for (int i = 0; i < _ripples.Length; i++)
            {
                if (!_ripples[i].active) continue;
                ref var r = ref _ripples[i];
                r.time += dt;
                float t = Mathf.Clamp01(r.time / r.duration);
                float ease = 1f - (1f - t) * (1f - t) * (1f - t); // 速く広がってゆっくり止まる
                var g = ripplePool[i];
                float size = r.radius * 2f * ease;
                g.rectTransform.sizeDelta = new Vector2(size, size);
                g.RingThickness = Mathf.Lerp(r.thickness, r.thickness * 0.3f, t);
                var col = r.color;
                col.a = r.alpha * (1f - t);
                g.color = col;
                if (t >= 1f)
                {
                    r.active = false;
                    g.gameObject.SetActive(false);
                }
            }
        }

        // ------------------------------------------------------------------
        // 粒
        // ------------------------------------------------------------------

        private void EmitParticles(Vector3 worldPos, Color color, int count, float speed, float size, float gravity, float lifetime)
        {
            if (particles == null || count <= 0) return;
            var main = particles.main;
            main.gravityModifier = gravity;

            var cam = Camera.main;
            Vector3 toCam = cam != null ? (cam.transform.position - worldPos).normalized : Vector3.back;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                if (dir == Vector2.zero) dir = Vector2.up;
                float s = speed * Random.Range(0.55f, 1.15f);
                p.position = worldPos + toCam * particleDepthOffset;
                p.velocity = new Vector3(dir.x * s, dir.y * s, 0f);
                p.startSize = size * Random.Range(0.6f, 1.3f);
                p.startLifetime = lifetime * Random.Range(0.75f, 1.25f);
                // 色は少しだけばらつかせる
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, effectConfig != null ? effectConfig.particleWhiteMix : 0.35f));
                particles.Emit(p, 1);
            }
        }

        // ------------------------------------------------------------------
        // 画面のゆれ
        // ------------------------------------------------------------------

        private void StartShake(float amplitude, float duration)
        {
            // 弱いゆれが強いゆれを打ち消さないよう、大きい方を残す
            float remaining = _shakeDuration > 0f ? _shakeAmp * (1f - _shakeTime / _shakeDuration) : 0f;
            if (amplitude < remaining) return;
            _shakeAmp = amplitude;
            _shakeDuration = Mathf.Max(0.01f, duration);
            _shakeTime = 0f;
            _shakeSeed = new Vector2(Random.value * 100f, Random.value * 100f);
        }

        private void UpdateShake(float dt)
        {
            if (shakeRoot == null) return;
            if (_shakeDuration <= 0f || _shakeTime >= _shakeDuration)
            {
                shakeRoot.anchoredPosition = Vector2.zero;
                _shakeDuration = 0f;
                return;
            }
            _shakeTime += dt;
            float k = 1f - Mathf.Clamp01(_shakeTime / _shakeDuration);
            float f = effectConfig != null ? effectConfig.shakeFrequency : 28f;
            float x = (Mathf.PerlinNoise(_shakeSeed.x, _shakeTime * f) * 2f - 1f);
            float y = (Mathf.PerlinNoise(_shakeSeed.y, _shakeTime * f) * 2f - 1f);
            shakeRoot.anchoredPosition = new Vector2(x, y) * (_shakeAmp * k * k);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateRipples(dt);
            UpdateShake(dt);
        }
    }
}
