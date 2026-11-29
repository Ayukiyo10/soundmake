using System.Collections.Generic;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 画面上部の「音符バー」。回答するたびにバーが伸び、
    /// 伸びた部分はその回答に応じた色になる。音符はバーの先端を進む。
    /// </summary>
    public sealed class NoteProgressView : MonoBehaviour, IGameView
    {
        [SerializeField] private NoteBarGraphic bar;
        [Tooltip("バーの先端を進む音符")]
        [SerializeField] private RectTransform note;
        [Tooltip("音符の横位置のずれ(先端からのオフセット)")]
        [SerializeField] private float noteOffsetX = 0f;

        private GameConfig _config;
        private GameEvents _events;
        private int _busy; // GameEvents に知らせている演出中の数
        private readonly List<Color> _colors = new List<Color>(16);
        private int _total = 1;
        private float _fill;
        private float _fillVelocity;
        private float _targetFill;
        private float _noteBaseY;
        private float _bounce; // 回答時に音符が跳ねる量(1→0)

        // 見た目(UiArt の「進捗の音符バー」から毎フレーム反映。プレイ中に Inspector で変えてもすぐ変わる)
        private TMP_Text _noteText;
        private Image _noteImage;
        private Graphic _trackGraphic;
        private Image _trackImage;
        private Color _lastAnswerColor = Color.white;

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            _events = events;
            _noteBaseY = note != null ? note.anchoredPosition.y : 0f;
            PrepareArt();
            events.ScreenChanged += OnScreenChanged;
            events.QuestionPresented += OnQuestionPresented;
            events.AnswerConfirmed += OnAnswerConfirmed;
            ResetAll();
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.QuestionPresented -= OnQuestionPresented;
            events.AnswerConfirmed -= OnAnswerConfirmed;
        }

        private void ResetAll()
        {
            StopAllCoroutines();
            _pendingFlights = 0;
            if (_busy > 0) { _events?.AddBusyEffects(-_busy); _busy = 0; }
            _punch = 0f;
            foreach (Transform child in (bar.canvas != null ? bar.canvas.rootCanvas.transform : transform))
                if (child.name == "FlyingNote") Destroy(child.gameObject);
            _colors.Clear();
            _fill = _targetFill = _fillVelocity = 0f;
            _bounce = 0f;
            _lastAnswerColor = Color.white;
            _questionIndex = -1;
            bar.SetColors(_colors);
            bar.SetFill(0f);
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen == GameScreen.Title) ResetAll();
        }

        private int _questionIndex = -1;
        private SamAxis _questionAxis;

        private void OnQuestionPresented(QuestionContext ctx)
        {
            _questionIndex = ctx.Index;
            _questionAxis = ctx.Axis;
            if (ctx.Total != _total)
            {
                _total = Mathf.Max(1, ctx.Total);
                bar.SetSegmentCount(_total);
            }
        }

        private void OnAnswerConfirmed(AnswerRecord r)
        {
            Color c = _config.GetAnswerColor(r.Axis, r.Value);
            var art = _config.uiArt;
            int index = _colors.Count + _pendingFlights;
            if (art != null && art.flyNoteOnAnswer && note != null && isActiveAndEnabled)
            {
                // 選んだイラストから音符が飛んでいき、着いたらバーが伸びる
                var slot = GameObject.Find("Slot" + r.Value);
                Vector3 from = slot != null ? slot.transform.position : note.position;
                _pendingFlights++;
                _busy++;
                _events?.AddBusyEffects(1);
                StartCoroutine(Fly(from, index, c, art.GetFlySprite(r.QuestionIndex, r.Axis)));
            }
            else Grow(c);
        }

        private int _pendingFlights;

        /// <summary>バーを1区切り伸ばす(音符が着いたとき)</summary>
        private void Grow(Color c)
        {
            _lastAnswerColor = c;
            _colors.Add(c);
            bar.SetColors(_colors);
            _targetFill = Mathf.Clamp01(_colors.Count / (float)_total);
            _bounce = 1f;
        }

        private System.Collections.IEnumerator Fly(Vector3 fromWorld, int index, Color color, Sprite custom)
        {
            var art = _config.uiArt;
            var canvas = bar.canvas != null ? bar.canvas.rootCanvas : null;
            Transform layer = canvas != null ? canvas.transform : transform;

            // 進捗の音符をそのまま複製して使う(絵・文字・色の設定が同じになる)
            var go = Instantiate(note.gameObject, layer, true);
            go.name = "FlyingNote";
            var rt = (RectTransform)go.transform;
            rt.SetAsLastSibling();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var baseScale = note.localScale;
            if (custom != null)
            {
                // 質問ごとの専用の絵に差し替える
                foreach (var tmp in go.GetComponentsInChildren<TMP_Text>(true)) tmp.enabled = false;
                var imgT = go.transform.Find("NoteImage");
                var img = imgT != null ? imgT.GetComponent<Image>() : null;
                if (img != null)
                {
                    img.enabled = true;
                    img.sprite = custom;
                    img.preserveAspect = true;
                    img.color = art.tintFlySprite && art.flyNoteAnswerColor ? new Color(color.r, color.g, color.b, 1f) : Color.white;
                }
            }
            else if (art.flyNoteAnswerColor)
            {
                foreach (var g in go.GetComponentsInChildren<Graphic>(true))
                {
                    var gc = g.color;
                    g.color = new Color(color.r, color.g, color.b, gc.a);
                }
            }
            var groups = go.GetComponent<CanvasGroup>();
            if (groups == null) groups = go.AddComponent<CanvasGroup>();
            groups.blocksRaycasts = false;

            var parent = (RectTransform)layer;
            Vector3 start = parent.InverseTransformPoint(fromWorld);

            // 1) その場で弾む(だんだん小さく。地面でつぶれて、空中でのびる)
            float t;
            int hops = Mathf.Max(1, art.flyHopCount);
            for (int h = 0; h < hops; h++)
            {
                float height = art.flyHopHeight * Mathf.Pow(0.5f, h);
                float dur = art.flyHopTime * Mathf.Pow(0.75f, h);
                t = 0f;
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / dur);
                    float air = Mathf.Sin(k * Mathf.PI);           // 0→1→0
                    rt.localPosition = start + Vector3.up * air * height;
                    float sq = art.flySquash * (1f - air) * (h == 0 && k < 0.5f ? 1f : 0.6f); // 地面ではつぶれる
                    float st = art.flySquash * 0.6f * air;          // 空中ではのびる
                    rt.localScale = Vector3.Scale(baseScale * art.flyNoteScale, new Vector3(1f + sq - st * 0.5f, 1f - sq + st, 1f));
                    yield return null;
                }
            }

            // 2) 山なりに飛ぶ(行き先が動いても追いかける)
            t = 0f;
            Vector3 launch = rt.localPosition;
            while (t < art.flyTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / art.flyTime);
                float e = k * k * (3f - 2f * k); // なめらかに
                Vector3 end = parent.InverseTransformPoint(FlyTargetWorld(art.flyTarget, index));
                Vector3 mid = (launch + end) * 0.5f + Vector3.up * art.flyArcHeight;
                Vector3 p = (1 - e) * (1 - e) * launch + 2 * (1 - e) * e * mid + e * e * end;
                rt.localPosition = p;
                float st = art.flySquash * 0.5f * Mathf.Sin(k * Mathf.PI); // 飛んでいる間は少しのびる
                float size = Mathf.Lerp(art.flyNoteScale, 0.7f, e);
                rt.localScale = Vector3.Scale(baseScale * size, new Vector3(1f - st * 0.5f, 1f + st, 1f));
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 2f) * 18f);
                yield return null;
            }

            // 3) 着いたらバーが伸びて、バーの音符が弾む。飛んできた音符は吸いこまれて消える
            _pendingFlights = Mathf.Max(0, _pendingFlights - 1);
            Grow(color);
            _punch = Mathf.Max(_punch, 1f);
            var s0 = rt.localScale;
            t = 0f;
            while (t < art.flyAbsorbTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / art.flyAbsorbTime);
                rt.localPosition = parent.InverseTransformPoint(FlyTargetWorld(art.flyTarget, index));
                rt.localScale = s0 * (1f - k);
                groups.alpha = 1f - k;
                yield return null;
            }
            Destroy(go);
            if (_busy > 0) { _busy--; _events?.AddBusyEffects(-1); }
        }

        private float _punch; // 音符が着いたときの、バーの音符の弾み(1→0)

        /// <summary>飛んでいく先(画面上の座標)</summary>
        private Vector3 FlyTargetWorld(FlyTarget target, int index)
        {
            float n = Mathf.Max(1, _total);
            switch (target)
            {
                case FlyTarget.BarNote: return note != null ? note.TransformPoint(note.rect.center) : BarPointWorld(_fill);
                case FlyTarget.BarSegment: return BarPointWorld((index + 0.5f) / n);
                default: return BarPointWorld((index + 1f) / n);
            }
        }

        /// <summary>バーの、全体の t(0〜1)の位置(画面上の座標)</summary>
        private Vector3 BarPointWorld(float t)
        {
            var barRt = bar.rectTransform;
            var r = barRt.rect;
            return barRt.TransformPoint(new Vector3(r.xMin + r.width * Mathf.Clamp01(t), r.center.y, 0f));
        }

        private void Update()
        {
            if (_config == null) return;
            float dt = Time.unscaledDeltaTime;
            _fill = Mathf.SmoothDamp(_fill, _targetFill, ref _fillVelocity, _config.noteBarSmoothTime, Mathf.Infinity, dt);
            bar.SetFill(_fill);
            ApplyArt();

            if (note == null) return;
            var barRt = bar.rectTransform;
            float width = barRt.rect.width;
            Vector2 offset = _config.uiArt != null ? _config.uiArt.noteOffset : Vector2.zero;
            float x = barRt.anchoredPosition.x - barRt.rect.width * barRt.pivot.x + width * _fill + noteOffsetX + offset.x;

            // ふわふわ上下に揺れる+回答時に跳ねる
            _bounce = Mathf.MoveTowards(_bounce, 0f, dt / Mathf.Max(0.01f, _config.noteBounceDuration));
            float bob = Mathf.Sin(Time.unscaledTime * _config.noteBobSpeed) * _config.noteBobAmplitude;
            float jump = Mathf.Sin(_bounce * Mathf.PI) * _config.noteBounceHeight;
            note.anchoredPosition = new Vector2(x, _noteBaseY + offset.y + bob + jump);

            // 飛んできた音符を受け取ったとき、ぽよんと弾む(のびて、つぶれて、戻る)
            float punchAmt = _config.uiArt != null ? _config.uiArt.flyArrivePunch : 0f;
            _punch = Mathf.MoveTowards(_punch, 0f, dt / 0.45f);
            float ph = (1f - _punch) * Mathf.PI * 3f;
            float wob = _punch * Mathf.Sin(ph) * punchAmt * 0.5f;
            note.localScale = new Vector3(1f - wob * 0.6f, 1f + wob, 1f) * (1f + _punch * punchAmt * 0.3f);
        }

        /// <summary>音符の絵・下地の絵を出すための Image を用意する(シーンを作り直さなくても使えるよう、なければここで作る)</summary>
        private void PrepareArt()
        {
            if (note != null)
            {
                _noteText = note.GetComponent<TMP_Text>();
                var t = note.Find("NoteImage");
                if (t == null)
                {
                    var go = new GameObject("NoteImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = note.gameObject.layer;
                    t = go.transform;
                    t.SetParent(note, false);
                    var rt = (RectTransform)t;
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
                _noteImage = t.GetComponent<Image>();
                _noteImage.raycastTarget = false;
                _noteImage.preserveAspect = true;
            }

            var track = transform.Find("Track");
            if (track != null)
            {
                _trackGraphic = track.GetComponent<Graphic>();
                var ti = transform.Find("TrackImage");
                if (ti == null)
                {
                    var go = new GameObject("TrackImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = track.gameObject.layer;
                    ti = go.transform;
                    ti.SetParent(transform, false);
                    ti.SetSiblingIndex(track.GetSiblingIndex() + 1);
                    var src = (RectTransform)track;
                    var rt = (RectTransform)ti;
                    rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
                    rt.anchoredPosition = src.anchoredPosition; rt.sizeDelta = src.sizeDelta;
                }
                _trackImage = ti.GetComponent<Image>();
                _trackImage.raycastTarget = false;
            }
            ApplyArt();
        }

        private void ApplyArt()
        {
            var art = _config != null ? _config.uiArt : null;
            if (art == null) return;

            // 音符
            if (note != null)
            {
                Color c = art.noteColorMode == NoteColorMode.LatestAnswer && _colors.Count > 0 ? _lastAnswerColor : art.noteColor;
                float size = art.noteSize;
                if (!Mathf.Approximately(note.sizeDelta.x, size) || !Mathf.Approximately(note.sizeDelta.y, size))
                    note.sizeDelta = new Vector2(size, size);
                Sprite noteSprite = art.GetNoteSprite(_questionIndex, _questionAxis, _questionIndex >= 0);
                bool useSprite = noteSprite != null && _noteImage != null;
                if (_noteImage != null)
                {
                    _noteImage.enabled = useSprite;
                    if (useSprite)
                    {
                        if (_noteImage.sprite != noteSprite)
                        {
                            if (_noteImage.sprite != null) _punch = Mathf.Max(_punch, 0.6f); // 絵が変わったら軽く弾む
                            _noteImage.sprite = noteSprite;
                        }
                        _noteImage.color = art.tintNoteSprite ? c : new Color(1f, 1f, 1f, c.a);
                    }
                }
                if (_noteText != null)
                {
                    _noteText.enabled = !useSprite;
                    string glyph = string.IsNullOrEmpty(art.noteGlyph) ? "♪" : art.noteGlyph;
                    if (_noteText.text != glyph) _noteText.text = glyph;
                    _noteText.fontSize = size * 0.8f;
                    _noteText.color = c;
                }
            }

            // 下地
            bool trackSprite = art.trackSprite != null && _trackImage != null;
            if (_trackImage != null)
            {
                _trackImage.enabled = trackSprite;
                if (trackSprite)
                {
                    if (_trackImage.sprite != art.trackSprite)
                    {
                        _trackImage.sprite = art.trackSprite;
                        _trackImage.type = art.trackSprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                    }
                    _trackImage.color = art.trackColor;
                }
            }
            if (_trackGraphic != null)
            {
                _trackGraphic.enabled = !trackSprite;
                _trackGraphic.color = art.trackColor;
            }

            // たまった部分
            if (bar.color != art.fillTint) bar.color = art.fillTint;
        }
    }
}
