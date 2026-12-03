using EmotionComposer.Core;
using EmotionComposer.Data;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// マウスを動かすと、カーソルの後ろにキラキラを出す(すべての画面で、いちばん手前に出す)。
    /// シーンは変えずに、実行時に専用のキャンバスを作る。設定は UiArt の「マウスのキラキラ」。
    /// </summary>
    public sealed class CursorSparkleView : MonoBehaviour
    {
        private struct Sparkle
        {
            public RectTransform rt;
            public Image image;
            public Vector2 velocity;
            public float age, life, size, spin;
            public Color color;
            public bool alive;
        }

        private UiArtConfig _art;
        private IdleInput _input;
        private RectTransform _root;
        private Sparkle[] _pool;
        private Sprite _sprite;
        private Vector2 _lastPos;
        private bool _hasLast;
        private float _carry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var flow = Object.FindAnyObjectByType<GameFlowController>();
            if (flow == null || flow.Config == null || flow.Config.uiArt == null || !flow.Config.uiArt.cursorSparkle) return;
            var go = new GameObject("CursorSparkles");
            DontDestroyOnLoad(go);
            go.AddComponent<CursorSparkleView>()._art = flow.Config.uiArt;
        }

        private void Start()
        {
            _input = new IdleInput();

            // 画面のいちばん手前に出す、クリックを邪魔しないキャンバス
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            _root = (RectTransform)transform;

            _sprite = _art.cursorSparkleSprite != null ? _art.cursorSparkleSprite : MakeStarSprite();
            int max = Mathf.Clamp(_art.cursorSparkleMax, 5, 200);
            _pool = new Sparkle[max];
            for (int i = 0; i < max; i++)
            {
                var go = new GameObject("Sparkle", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_root, false);
                var img = go.GetComponent<Image>();
                img.sprite = _sprite;
                img.raycastTarget = false;
                img.preserveAspect = true;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                go.SetActive(false);
                _pool[i] = new Sparkle { rt = rt, image = img };
            }
        }

        private void Update()
        {
            if (_pool == null) return;
            float dt = Time.unscaledDeltaTime;
            // 画面の大きさに合わせる(1920×1080 を基準にした大きさで書いている)
            float scale = Screen.height / 1080f;

            if (_input.TryGetMouse(out var pos) && pos.x >= 0 && pos.y >= 0 && pos.x <= Screen.width && pos.y <= Screen.height)
            {
                if (_hasLast)
                {
                    float moved = Vector2.Distance(pos, _lastPos);
                    // 画面の外から戻ったときなど、大きく飛んだときは出さない
                    if (moved < 400f * scale)
                    {
                        _carry += moved;
                        float step = Mathf.Max(2f, _art.cursorSparkleSpacing) * scale;
                        int count = Mathf.Min(6, (int)(_carry / step));
                        // 動いた道のりに沿って、等間隔に出す
                        for (int i = 0; i < count; i++) Spawn(Vector2.Lerp(_lastPos, pos, (i + 1f) / count), scale);
                        _carry = count >= 6 ? 0f : _carry - count * step;
                    }
                }
                _lastPos = pos;
                _hasLast = true;
            }

            for (int i = 0; i < _pool.Length; i++)
            {
                ref var s = ref _pool[i];
                if (!s.alive) continue;
                s.age += dt;
                float k = s.age / s.life;
                if (k >= 1f)
                {
                    s.alive = false;
                    s.rt.gameObject.SetActive(false);
                    continue;
                }
                s.velocity.y -= 30f * scale * dt; // ゆっくり落ちる
                s.rt.anchoredPosition += s.velocity * dt;
                // ぱっと大きくなって、きらっと光りながら小さく消える
                float grow = k < 0.2f ? Mathf.SmoothStep(0f, 1f, k / 0.2f) : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.2f) / 0.8f);
                float twinkle = 0.85f + 0.15f * Mathf.Sin(s.age * 30f + i);
                float size = s.size * grow * twinkle;
                s.rt.sizeDelta = new Vector2(size, size);
                s.rt.localRotation = Quaternion.Euler(0f, 0f, s.spin * s.age);
                var c = s.color;
                c.a *= Mathf.Clamp01(1.2f - k);
                s.image.color = c;
            }
        }

        private void Spawn(Vector2 at, float scale)
        {
            int idx = -1;
            float oldest = -1f;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].alive) { idx = i; break; }
                if (_pool[i].age > oldest) { oldest = _pool[i].age; idx = i; }
            }
            if (idx < 0) return;

            ref var s = ref _pool[idx];
            var colors = _art.cursorSparkleColors;
            s.color = colors != null && colors.Length > 0 ? colors[Random.Range(0, colors.Length)] : Color.white;
            s.size = Random.Range(_art.cursorSparkleSize.x, _art.cursorSparkleSize.y) * scale;
            s.life = _art.cursorSparkleLifetime * Random.Range(0.75f, 1.25f);
            s.age = 0f;
            s.spin = Random.Range(-90f, 90f);
            float drift = _art.cursorSparkleDrift * scale;
            s.velocity = new Vector2(Random.Range(-drift, drift), Random.Range(-drift * 0.3f, drift));
            s.rt.anchoredPosition = at + Random.insideUnitCircle * _art.cursorSparkleSpread * scale;
            s.rt.sizeDelta = Vector2.zero;
            s.image.color = s.color;
            s.alive = true;
            s.rt.gameObject.SetActive(true);
            s.rt.SetAsLastSibling();
        }

        /// <summary>4つの角がある星(ふんわり光る)をプログラムで描く</summary>
        private static Sprite MakeStarSprite()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                // 角が細くとがった星
                float star = Mathf.Sqrt(Mathf.Abs(u)) + Mathf.Sqrt(Mathf.Abs(v));
                float a = Mathf.Clamp01((1f - star) / 0.25f);
                // まんなかのふんわりした光
                float r2 = u * u + v * v;
                a = Mathf.Max(a, Mathf.Exp(-r2 * 14f) * 0.8f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
