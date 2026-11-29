using System.Collections.Generic;
using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// UiArt の「フォント」「文字の色(場面ごと)」を、画面のすべての文字に反映する。
    /// シーンを作り直さなくても使えるよう、ゲーム開始時に自動で追加される。
    /// プレイ中に Inspector で設定を変えても、その場で反映される。
    /// </summary>
    public sealed class TextStyleApplier : MonoBehaviour
    {
        private enum Role { None, Main, Sub, Accent }

        private sealed class Entry
        {
            public TMP_Text text;
            public TMP_FontAsset baseFont;
            public float baseSize;
            public Color origColor;
            public Role role;
            public GameScreen screen;  // 0 なら、そのときの場面に合わせる(上部の進捗バーなど)
            public bool isName;
            public bool keepColor;     // ボタンの文字・音符など、色を変えないもの
            public ArtPanel panel;     // 会話の枠(UiArt の「文字の色を変える」が優先)
            public bool nameColored;
            public float fontScale = 1f;
            public float baseLineSpacing;
        }

        private GameFlowController _flow;
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly HashSet<TMP_Text> _known = new HashSet<TMP_Text>();
        private readonly Dictionary<Font, TMP_FontAsset> _fontCache = new Dictionary<Font, TMP_FontAsset>();
        private float _nextScan;
        private Font _appliedMain, _appliedName;
        private float _appliedMainScale = -1f, _appliedNameScale = -1f;
        private bool _fontsDirty = true;

        // ---- 位置と大きさ(UiArt の「文字の位置と大きさ」) ----
        private sealed class Place
        {
            public GameScreen screen;
            public string objectName;
            public System.Func<UiArtConfig, TextPlace> get;
            public RectTransform rt;
            public TMP_Text text;        // 文字なら大きさは文字サイズで、枠なら拡大で
            public Vector2 basePos;
            public Vector3 baseScale;
            public bool resolved;
        }

        private readonly List<Place> _places = new List<Place>
        {
            P(GameScreen.Title, "TitleText", a => a.titleTitle),
            P(GameScreen.Title, "Subtitle", a => a.titleSubtitle),
            P(GameScreen.Intro, "TextBox", a => a.introDialogBox),
            P(GameScreen.Intro, "NamePlate", a => a.introNamePlate),
            P(GameScreen.Intro, "Body", a => a.introBody),
            P(GameScreen.Intro, "Name", a => a.introName),
            P(GameScreen.Intro, "AdvanceMark", a => a.introAdvanceMark),
            P(GameScreen.Question, "QuestionText", a => a.questionText),
            P(GameScreen.Question, "Q", a => a.questionMark),
            P(GameScreen.Composing, "Message", a => a.composingMessage),
            P(GameScreen.Result, "TitleText", a => a.resultTitle),
            P(GameScreen.Result, "DetailText", a => a.resultDetail),
            P(GameScreen.Result, "Question", a => a.resultRatingQuestion),
            P(GameScreen.Result, "Thanks", a => a.resultThanks),
            P(GameScreen.Result, "Caption", a => a.resultQrCaption),
            P(GameScreen.Result, "Hint", a => a.resultQrHint),
            P(GameScreen.Result, "QrTopNote", a => a.resultQrTopNote),
            P(GameScreen.Result, "EmotionSummary", a => a.resultSummaryPanel),
            P(GameScreen.Result, "Title", a => a.resultSummaryTitle),
            P(GameScreen.Result, "快さ", a => a.resultSummaryAxisNames),
            P(GameScreen.Result, "高ぶり", a => a.resultSummaryAxisNames),
            P(GameScreen.Result, "強さ", a => a.resultSummaryAxisNames),
            P(GameScreen.Result, "快さLow", a => a.resultSummaryEndLabels),
            P(GameScreen.Result, "快さHigh", a => a.resultSummaryEndLabels),
            P(GameScreen.Result, "高ぶりLow", a => a.resultSummaryEndLabels),
            P(GameScreen.Result, "高ぶりHigh", a => a.resultSummaryEndLabels),
            P(GameScreen.Result, "強さLow", a => a.resultSummaryEndLabels),
            P(GameScreen.Result, "強さHigh", a => a.resultSummaryEndLabels),
            P(GameScreen.Result, "FitRating", a => a.resultRatingArea),
            P(GameScreen.Result, "ShareQr", a => a.resultQrArea),
        };

        private readonly Dictionary<TMP_Text, Place> _placeByText = new Dictionary<TMP_Text, Place>();

        private static Place P(GameScreen s, string name, System.Func<UiArtConfig, TextPlace> get) =>
            new Place { screen = s, objectName = name, get = get };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var flow = Object.FindAnyObjectByType<GameFlowController>();
            if (flow != null && flow.GetComponent<TextStyleApplier>() == null)
                flow.gameObject.AddComponent<TextStyleApplier>();
        }

        private static TextStyleApplier _instance;

        private void Awake()
        {
            _flow = GetComponent<GameFlowController>();
            _instance = this;
        }

        /// <summary>
        /// あとから作った文字にも、すぐにフォント・大きさ・位置・色を反映する
        /// (次の見回り(1秒ごと)を待つと、一瞬だけ元の大きさで見えてしまうため)
        /// </summary>
        public static void RefreshNow()
        {
            var self = _instance;
            if (self == null || self.Art == null) return;
            self.Scan();
            self.ApplyFonts(self.Art);
            self.ApplyPlaces(self.Art);
            self.ApplySizes(self.Art);
            self.ApplyColors(self.Art);
        }

        private UiArtConfig Art => _flow != null && _flow.Config != null ? _flow.Config.uiArt : null;

        private void LateUpdate()
        {
            var art = Art;
            if (art == null) return;

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 1f;
                Scan();
            }
            ApplyFonts(art);
            ApplyPlaces(art);
            ApplySizes(art);
            ApplyColors(art);
        }

        // ---- 文字を集める ----

        private void Scan()
        {
            var cfg = _flow.Config;
            var texts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in texts)
            {
                if (t == null || _known.Contains(t)) continue;
                _known.Add(t);
                var e = new Entry
                {
                    text = t,
                    baseFont = t.font,
                    baseSize = t.fontSize,
                    baseLineSpacing = t.lineSpacing,
                    origColor = t.color,
                    role = Classify(t.color, cfg),
                };
                var view = t.GetComponentInParent<ScreenView>(true);
                if (view != null && IsSingle(view.VisibleOn)) e.screen = view.VisibleOn;
                e.isName = t.gameObject.name == "Name" && t.GetComponentInParent<IntroView>(true) != null;
                e.keepColor = e.isName
                              || t.GetComponentInParent<Button>(true) != null
                              || t.GetComponentInParent<NoteProgressView>(true) != null
                              || t.GetComponentInParent<LayerIconsView>(true) != null;
                e.panel = t.GetComponentInParent<ArtPanel>(true);
                _entries.Add(e);
                _fontsDirty = true;
            }
            _entries.RemoveAll(x => x.text == null);
            ResolvePlaces();
        }

        private void ResolvePlaces()
        {
            var views = Object.FindObjectsByType<ScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var p in _places)
            {
                if (p.resolved) continue;
                foreach (var v in views)
                {
                    if (v.VisibleOn != p.screen) continue;
                    var t = FindDeep(v.transform, p.objectName);
                    if (t == null) continue;
                    p.rt = t as RectTransform;
                    if (p.rt == null) break;
                    p.text = t.GetComponent<TMP_Text>();
                    p.basePos = p.rt.anchoredPosition;
                    p.baseScale = p.rt.localScale;
                    p.resolved = true;
                    if (p.text != null) _placeByText[p.text] = p;
                    break;
                }
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c;
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        private void ApplyPlaces(UiArtConfig art)
        {
            foreach (var p in _places)
            {
                if (!p.resolved || p.rt == null) continue;
                var tp = p.get(art);
                Vector2 off = tp != null ? tp.offset : Vector2.zero;
                float size = tp != null ? tp.size : 1f;
                Vector2 pos = p.basePos + off;
                if (p.rt.anchoredPosition != pos) p.rt.anchoredPosition = pos;
                if (p.text == null)
                {
                    Vector3 sc = p.baseScale * size;
                    if (p.rt.localScale != sc) p.rt.localScale = sc;
                }
            }
        }

        private static bool IsSingle(GameScreen s) => s != GameScreen.None && ((int)s & ((int)s - 1)) == 0;

        private static Role Classify(Color c, GameConfig cfg)
        {
            if (cfg == null) return Role.None;
            if (Near(c, cfg.textColor)) return Role.Main;
            if (Near(c, cfg.subTextColor)) return Role.Sub;
            if (Near(c, cfg.accentColor)) return Role.Accent;
            return Role.None;
        }

        private static bool Near(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.03f && Mathf.Abs(a.g - b.g) < 0.03f && Mathf.Abs(a.b - b.b) < 0.03f;

        // ---- フォント ----

        private void ApplyFonts(UiArtConfig art)
        {
            if (!_fontsDirty && art.mainFont == _appliedMain && art.nameFont == _appliedName
                && Mathf.Approximately(art.mainFontScale, _appliedMainScale)
                && Mathf.Approximately(art.nameFontScale, _appliedNameScale)) return;

            _appliedMain = art.mainFont;
            _appliedName = art.nameFont;
            _appliedMainScale = art.mainFontScale;
            _appliedNameScale = art.nameFontScale;
            _fontsDirty = false;

            foreach (var e in _entries)
            {
                if (e.text == null) continue;
                Font src = e.isName && art.nameFont != null ? art.nameFont : art.mainFont;
                float scale = src == null ? 1f : (e.isName && art.nameFont != null ? art.nameFontScale : art.mainFontScale);
                TMP_FontAsset fa = src != null ? GetFontAsset(src, e.baseFont) : null;
                var target = fa != null ? fa : e.baseFont;
                if (e.text.font != target) e.text.font = target;
                e.fontScale = scale;
            }
        }

        /// <summary>文字の大きさ = 元の大きさ × フォントの倍率 × 「文字の位置と大きさ」の倍率</summary>
        private void ApplySizes(UiArtConfig art)
        {
            foreach (var e in _entries)
            {
                if (e.text == null) continue;
                float place = 1f, line = art.lineSpacing;
                if (_placeByText.TryGetValue(e.text, out var p))
                {
                    var tp = p.get(art);
                    if (tp != null) { place = tp.size; line += tp.lineSpacing; }
                }
                float size = e.baseSize * e.fontScale * place;
                if (!Mathf.Approximately(e.text.fontSize, size)) e.text.fontSize = size;
                // TMP の lineSpacing は文字の高さの 1/100 単位(= %)
                float spacing = e.baseLineSpacing + line;
                if (!Mathf.Approximately(e.text.lineSpacing, spacing)) e.text.lineSpacing = spacing;
            }
        }

        private TMP_FontAsset GetFontAsset(Font font, TMP_FontAsset fallback)
        {
            if (_fontCache.TryGetValue(font, out var cached)) return cached;
            TMP_FontAsset fa = null;
            try
            {
                fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048,
                    AtlasPopulationMode.Dynamic, true);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[フォント] {font.name} を読み込めませんでした: {ex.Message}");
            }
            if (fa != null)
            {
                fa.name = font.name + " (runtime)";
                // このフォントにない文字(♪ ▼ など)は、元のフォントで出す
                if (fallback != null)
                {
                    fa.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                    if (!fa.fallbackFontAssetTable.Contains(fallback)) fa.fallbackFontAssetTable.Add(fallback);
                }
                Debug.Log($"[フォント] {font.name} を使います");
            }
            else
            {
                Debug.LogWarning($"[フォント] {font.name} は使えないため、元のフォントのままにします" +
                                 "(フォントの Import Settings で Include Font Data が ON か確認してください)");
            }
            _fontCache[font] = fa;
            return fa;
        }

        // ---- 色 ----

        private void ApplyColors(UiArtConfig art)
        {
            GameScreen current = _flow.CurrentScreen;
            foreach (var e in _entries)
            {
                var t = e.text;
                if (t == null) continue;

                if (e.isName)
                {
                    if (art.overrideNameColor) { SetRgb(t, art.nameColor); e.nameColored = true; }
                    else if (e.nameColored) { SetRgb(t, e.origColor); e.nameColored = false; }
                    continue;
                }
                if (e.keepColor || e.role == Role.None) continue;
                if (e.panel != null && art.overrideTextColors && art.dialogBox != null) continue;

                var colors = art.GetTextColors(e.screen != GameScreen.None ? e.screen : current);
                Color target = colors == null ? e.origColor
                    : e.role == Role.Main ? colors.main
                    : e.role == Role.Sub ? colors.sub
                    : colors.accent;
                SetRgb(t, target);
            }
        }

        /// <summary>色だけ変えて、透明度(フェードなど)はそのまま</summary>
        private static void SetRgb(TMP_Text t, Color rgb)
        {
            var c = t.color;
            if (Mathf.Approximately(c.r, rgb.r) && Mathf.Approximately(c.g, rgb.g) && Mathf.Approximately(c.b, rgb.b)) return;
            t.color = new Color(rgb.r, rgb.g, rgb.b, c.a);
        }
    }
}
