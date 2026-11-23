using System;
using System.Collections.Generic;
using System.IO;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Effects;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Playback;
using EmotionComposer.Music.Synth;
using EmotionComposer.UI;
using EmotionComposer.UI.Graphics;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EmotionComposer.EditorTools
{
    /// <summary>
    /// Tools/Setup Game Scene : ゲームに必要なアセットとシーン(UI含む)を自動生成する。
    /// 何度実行してもよい(シーンは作り直し、設定アセットは既存のものを使う)。
    /// </summary>
    public static class GameSceneSetup
    {
        private const string Root = "Assets/EmotionComposer";
        private const string SettingsDir = Root + "/Settings";
        private const string ScenesDir = Root + "/Scenes";
        private const string FontsDir = Root + "/Fonts";
        private const string ScenePath = ScenesDir + "/Main.unity";
        private const string GameConfigPath = SettingsDir + "/GameConfig.asset";
        private const string QuestionDbPath = SettingsDir + "/QuestionDatabase.asset";
        private const string EmotionConfigPath = SettingsDir + "/EmotionConfig.asset";
        private const string MusicConfigPath = SettingsDir + "/MusicConfig.asset";
        private const string InstrumentBankPath = SettingsDir + "/InstrumentBank.asset";
        private const string ComposerConfigPath = SettingsDir + "/ComposerConfig.asset";
        private const string EffectConfigPath = SettingsDir + "/EffectConfig.asset";
        private const string ShareConfigPath = SettingsDir + "/ShareConfig.asset";
        private const string DialogueConfigPath = SettingsDir + "/DialogueConfig.asset";
        private const string SamArtPath = SettingsDir + "/SamArt.asset";
        private const string GeneratedDir = SettingsDir + "/Generated";
        private const string SoftDotPath = GeneratedDir + "/SoftDot.png";
        private const string ParticleMaterialPath = GeneratedDir + "/SoftParticle.mat";
        private const int RipplePoolSize = 8;
        private const string SourceFontPath = FontsDir + "/NotoSansJP-Regular.otf";
        private const string FontAssetPath = FontsDir + "/NotoSansJP-Regular SDF.asset";

        private const float W = 1920f;
        private const float H = 1080f;

        [MenuItem("Tools/Setup Game Scene")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Setup] プレイ中は実行できません。再生を止めてから実行してください。");
                return;
            }
            EnsureFolder(SettingsDir);
            EnsureFolder(ScenesDir);
            EnsureFolder(FontsDir);

            LoadOrCreate<GameConfig>(GameConfigPath, null);
            LoadOrCreate<EmotionConfig>(EmotionConfigPath, null);
            LoadOrCreate<MusicConfig>(MusicConfigPath, null);
            LoadOrCreate<InstrumentBank>(InstrumentBankPath, b => b.EditorSetPatches(DefaultInstruments.Create()));
            LoadOrCreate<ComposerConfig>(ComposerConfigPath, cc => cc.materials = DefaultMaterials.Create());
            LoadOrCreate<EffectConfig>(EffectConfigPath, null);
            LoadOrCreate<ShareConfig>(ShareConfigPath, null);
            LoadOrCreate<DialogueConfig>(DialogueConfigPath, null);
            SamArtAssigner.GetOrCreate();
            EnsureFolder(SamArtAssigner.SamDir);
            EnsureFolder(NaviArtAssigner.NaviDir);
            UiArtAssigner.GetOrCreate();
            EnsureFolder(UiArtAssigner.UiDir);
            EnsureFolder(BgmAssigner.AudioDir);
            EnsureParticleMaterial();
            LoadOrCreate<QuestionDatabase>(QuestionDbPath,
                d => d.EditorSetContents(DefaultContent.Questions(), DefaultContent.Axes()));
            EnsureFontAsset();

            // 新しいシーンを開くと読み込み済みのアセットが解放されることがあるため、
            // シーンを作ってからアセットを読み直す
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var db = AssetDatabase.LoadAssetAtPath<QuestionDatabase>(QuestionDbPath);
            var emotionConfig = AssetDatabase.LoadAssetAtPath<EmotionConfig>(EmotionConfigPath);
            var musicConfig = AssetDatabase.LoadAssetAtPath<MusicConfig>(MusicConfigPath);
            var bank = AssetDatabase.LoadAssetAtPath<InstrumentBank>(InstrumentBankPath);
            var composerConfig = AssetDatabase.LoadAssetAtPath<ComposerConfig>(ComposerConfigPath);
            var effectConfig = AssetDatabase.LoadAssetAtPath<EffectConfig>(EffectConfigPath);
            var shareConfig = AssetDatabase.LoadAssetAtPath<ShareConfig>(ShareConfigPath);
            var dialogueConfig = AssetDatabase.LoadAssetAtPath<DialogueConfig>(DialogueConfigPath);
            var particleMaterial = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null) font = TMP_Settings.defaultFontAsset;

            BuildScene(scene, config, emotionConfig, musicConfig, bank, composerConfig, effectConfig, shareConfig, dialogueConfig, particleMaterial, db, font);
            Debug.Log("[Setup] シーンを生成しました: " + ScenePath);
        }

        // ------------------------------------------------------------------
        // アセット
        // ------------------------------------------------------------------

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static T LoadOrCreate<T>(string path, Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>日本語フォントからTMP用の動的フォントアセットを作る。</summary>
        private static TMP_FontAsset EnsureFontAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (font == null)
            {
                Debug.LogWarning($"[Setup] 日本語フォントが見つかりません: {SourceFontPath}\n既定のフォントを使うため、日本語は表示されません。");
                return TMP_Settings.defaultFontAsset;
            }

            var fa = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            fa.name = Path.GetFileNameWithoutExtension(FontAssetPath);
            AssetDatabase.CreateAsset(fa, FontAssetPath);

            // アトラスとマテリアルをサブアセットとして保存する
            if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
            {
                fa.atlasTextures[0].name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            }
            if (fa.material != null)
            {
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        // ------------------------------------------------------------------
        // シーン
        // ------------------------------------------------------------------

        private static void BuildScene(Scene scene, GameConfig config, EmotionConfig emotionConfig, MusicConfig musicConfig,
            InstrumentBank bank, ComposerConfig composerConfig, EffectConfig effectConfig, ShareConfig shareConfig, DialogueConfig dialogueConfig, Material particleMaterial,
            QuestionDatabase db, TMP_FontAsset font)
        {
            var ui = new UiFactory(font);

            // カメラ
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            // EventSystem(Input System があればその入力モジュールを使う)
            var esGo = new GameObject("EventSystem", typeof(EventSystem));
            var inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null) esGo.AddComponent(inputModuleType);
            else esGo.AddComponent<StandaloneInputModule>();

            // Canvas(パーティクルを重ねられるよう Screen Space - Camera)
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, H);
            // Expand: 16:9 以外の画面でも 1920x1080 の枠が必ず全部入る(はみ出さず、余白で調整する)
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var canvasRt = (RectTransform)canvasGo.transform;

            BuildBackground(canvasRt, effectConfig);
            // 画面のゆれはこの下だけに掛ける(背景は動かさない)
            // 1920x1080 の枠を画面の中央に置く。16:9 以外の画面やエディタの Game ビューでも、
            // 左右(または上下)の余白が均等になり、画面の中身が真ん中に来る(背景は画面いっぱいのまま)
            var shakeRoot = UiFactory.NewRect("ShakeRoot", canvasRt);
            shakeRoot.anchorMin = new Vector2(0.5f, 0.5f);
            shakeRoot.anchorMax = new Vector2(0.5f, 0.5f);
            shakeRoot.pivot = new Vector2(0.5f, 0.5f);
            shakeRoot.sizeDelta = new Vector2(W, H);
            shakeRoot.anchoredPosition = Vector2.zero;
            var screens = ui.Container("Screens", shakeRoot);
            BuildTitle(ui, screens, config);
            BuildIntro(ui, screens, config, dialogueConfig);
            BuildQuestion(ui, screens, config, db);
            BuildCompose(ui, screens, config);
            BuildResult(ui, screens, config, shareConfig);
            BuildHud(ui, shakeRoot, config, db);
            var ripples = BuildRipples(shakeRoot);

            // 音楽(シンセ+シーケンサー+ゲームとの接続)
            var musicGo = new GameObject("Music");
            musicGo.AddComponent<AudioSource>();
            var synth = musicGo.AddComponent<ProceduralSynth>();
            UiFactory.Set(synth, "bank", bank);
            UiFactory.Set(synth, "config", musicConfig);
            var sequencer = musicGo.AddComponent<MusicSequencer>();
            UiFactory.Set(sequencer, "synth", synth);
            UiFactory.Set(sequencer, "config", musicConfig);
            var director = musicGo.AddComponent<MusicDirector>();
            UiFactory.Set(director, "sequencer", sequencer);
            UiFactory.Set(director, "composerConfig", composerConfig);
            UiFactory.Set(director, "musicConfig", musicConfig);
            var sfx = musicGo.AddComponent<SfxGenerator>();
            UiFactory.Set(sfx, "synth", synth);
            UiFactory.Set(sfx, "director", director);
            UiFactory.Set(sfx, "sequencer", sequencer);
            var exporter = musicGo.AddComponent<SongExporter>();
            UiFactory.Set(exporter, "director", director);
            UiFactory.Set(exporter, "bank", bank);
            UiFactory.Set(exporter, "config", musicConfig);
            var share = musicGo.AddComponent<SongShareService>();
            UiFactory.Set(share, "config", shareConfig);

            // BGM(タイトルと会話の画面だけ。2つの音源を交互に使ってフェードで切り替える)
            var bgmGo = new GameObject("Bgm");
            bgmGo.transform.SetParent(musicGo.transform, false);
            var bgm = bgmGo.AddComponent<BgmPlayer>();
            UiFactory.Set(bgm, "sourceA", MakeBgmSource("SourceA", bgmGo.transform));
            UiFactory.Set(bgm, "sourceB", MakeBgmSource("SourceB", bgmGo.transform));

            // 選択・決定の演出
            var particleGo = new GameObject("SelectionParticles");
            var ps = particleGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var psMain = ps.main;
            psMain.playOnAwake = false;
            var psRenderer = particleGo.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = particleMaterial;
            psRenderer.sortingOrder = 50; // UIより手前
            var effectsRt = ui.Container("Effects", canvasRt);
            var effects = effectsRt.gameObject.AddComponent<EffectController>();
            UiFactory.Set(effects, "effectConfig", effectConfig);
            UiFactory.Set(effects, "shakeRoot", shakeRoot);
            UiFactory.SetArray(effects, "ripplePool", ripples);
            UiFactory.Set(effects, "particles", ps);
            UiFactory.Set(effects, "sfxPlayer", sfx);

            // ゲーム進行
            var flowGo = new GameObject("GameFlow");
            var flow = flowGo.AddComponent<GameFlowController>();
            UiFactory.Set(flow, "questions", db);
            UiFactory.Set(flow, "config", config);
            UiFactory.Set(flow, "emotionConfig", emotionConfig);
            UiFactory.Set(flow, "intro", dialogueConfig);
            var logger = flowGo.AddComponent<SessionLogger>();
            UiFactory.Set(logger, "flow", flow);
            UiFactory.Set(logger, "director", director);
            UiFactory.SetArray(flow, "viewRoots", new Object[] { canvasRt, musicGo.transform, flowGo.transform });

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
        }

        private static void AddSceneToBuild(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static T AddScreen<T>(UiFactory ui, Transform parent, string name, GameScreen visibleOn) where T : ScreenView
        {
            var rt = ui.Container(name, parent);
            rt.gameObject.AddComponent<CanvasGroup>();
            var view = rt.gameObject.AddComponent<T>();
            UiFactory.SetInt(view, "visibleOn", (int)visibleOn);
            return view;
        }

        private static void BuildBackground(RectTransform canvas, EffectConfig effectConfig)
        {
            var rt = UiFactory.Stretch(UiFactory.NewRect("Background", canvas));
            var g = rt.gameObject.AddComponent<GradientGraphic>();
            g.raycastTarget = false;
            var view = rt.gameObject.AddComponent<BackgroundView>();
            UiFactory.Set(view, "gradient", g);
            UiFactory.Set(view, "effectConfig", effectConfig);
            UiFactory.Set(view, "imageA", MakeBackgroundImage("ImageA", rt));
            UiFactory.Set(view, "imageB", MakeBackgroundImage("ImageB", rt));
        }

        private static AudioSource MakeBgmSource(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.volume = 0f;
            s.spatialBlend = 0f;
            return s;
        }

        /// <summary>会話の枠・名前の札に、絵で差し替えるための部品(ArtPanel)を付ける。</summary>
        private static void AttachPanel(Graphic shape, PanelKind kind, TMP_Text text)
        {
            var artRt = UiFactory.Stretch(UiFactory.NewRect("Art", shape.transform));
            artRt.SetAsFirstSibling(); // 文字より後ろ
            var img = artRt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.enabled = false;
            var panel = shape.gameObject.AddComponent<ArtPanel>();
            UiFactory.SetInt(panel, "kind", (int)kind);
            UiFactory.Set(panel, "shape", shape);
            UiFactory.Set(panel, "art", img);
            UiFactory.Set(panel, "text", text);
        }

        /// <summary>背景の絵。画面の縦横比が違っても隙間ができないよう、はみ出す側を切って画面を覆う。</summary>
        private static Image MakeBackgroundImage(string name, RectTransform parent)
        {
            var r = UiFactory.NewRect(name, parent);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(W, H);
            r.anchoredPosition = Vector2.zero;
            var img = r.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            img.enabled = false;
            var fitter = r.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = W / H;
            return img;
        }

        /// <summary>ボタンに、絵で差し替えるための部品(ArtButton)を付ける。</summary>
        private static void AttachArt(Button b, ButtonKind kind)
        {
            var artRt = UiFactory.Stretch(UiFactory.NewRect("Art", b.transform));
            artRt.SetAsFirstSibling(); // 文字より後ろ
            var img = artRt.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.enabled = false;
            var ab = b.gameObject.AddComponent<ArtButton>();
            UiFactory.Set(ab, "button", b);
            UiFactory.Set(ab, "shape", b.targetGraphic);
            UiFactory.Set(ab, "art", img);
            UiFactory.Set(ab, "label", b.GetComponentInChildren<TextMeshProUGUI>());
            UiFactory.SetInt(ab, "kind", (int)kind);
        }

        /// <summary>波紋用の輪を必要数だけ作る(使い回す)</summary>
        private static Object[] BuildRipples(Transform parent)
        {
            var root = UiFactory.Stretch(UiFactory.NewRect("Ripples", parent));
            var list = new Object[RipplePoolSize];
            for (int i = 0; i < RipplePoolSize; i++)
            {
                var rt = UiFactory.NewRect("Ripple" + i, root);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = Vector2.zero;
                var g = rt.gameObject.AddComponent<CircleGraphic>();
                g.RingThickness = 4f;
                g.raycastTarget = false;
                g.color = new Color(1f, 1f, 1f, 0f);
                rt.gameObject.SetActive(false);
                list[i] = g;
            }
            return list;
        }

        /// <summary>粒用のやわらかい丸テクスチャとマテリアルを作る(画像素材の代わりにコードで生成)</summary>
        private static void EnsureParticleMaterial()
        {
            EnsureFolder(GeneratedDir);
            if (!File.Exists(SoftDotPath))
            {
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float c = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                File.WriteAllBytes(SoftDotPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(SoftDotPath);
                if (AssetImporter.GetAtPath(SoftDotPath) is TextureImporter imp)
                {
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = false;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.SaveAndReimport();
                }
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath) != null) return;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftDotPath);
            var urp = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material mat;
            if (urp != null)
            {
                // URPのパーティクル用シェーダーを「半透明・加算」で使う
                mat = new Material(urp);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.SetTexture("_BaseMap", texture);
                mat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            }
            AssetDatabase.CreateAsset(mat, ParticleMaterialPath);
            AssetDatabase.SaveAssets();
        }

        private static void BuildTitle(UiFactory ui, Transform parent, GameConfig c)
        {
            var view = AddScreen<TitleView>(ui, parent, "Title", GameScreen.Title);
            var t = view.transform;
            ui.Text(t, "TitleText", "ココロのおと", 120, c.textColor, TextAlignmentOptions.Center, 0, 250, W, 160, true);
            ui.Text(t, "Subtitle", "9つの質問に答えると、いまのあなたの気持ちから曲が生まれます", 32, c.subTextColor,
                TextAlignmentOptions.Center, 0, 430, W, 60);

            // 飾り:快さのピクトグラムを5つ並べる
            float size = 110f, gap = 40f;
            float x0 = (W - (size * 5 + gap * 4)) * 0.5f;
            for (int i = 0; i < 5; i++)
            {
                var rt = UiFactory.Place(UiFactory.NewRect("Deco" + i, t), x0 + i * (size + gap), 540, size, size);
                var p = rt.gameObject.AddComponent<SamPictogramGraphic>();
                p.raycastTarget = false;
                var col = c.valenceColor;
                col.a = 0.55f;
                p.Set(SamAxis.Valence, i / 4f, col);
            }

            var start = ui.Button(t, "StartButton", "はじめる", 44, c.accentColor, new Color(0.08f, 0.09f, 0.16f),
                (W - 420) * 0.5f, 760, 420, 110, 55);
            AttachArt(start, ButtonKind.Start);
            UiFactory.Set(view, "startButton", start);
        }

        private static void BuildQuestion(UiFactory ui, Transform parent, GameConfig c, QuestionDatabase db)
        {
            var view = AddScreen<SamInputView>(ui, parent, "Question", GameScreen.Question);
            var t = view.transform;

            // 「Q」+お題文+下線(フェードインさせるためにまとめる)
            var header = ui.Container("Header", t);
            var headerGroup = header.gameObject.AddComponent<CanvasGroup>();
            headerGroup.interactable = false;
            headerGroup.blocksRaycasts = false;
            ui.Text(header, "Q", "Q", 76, c.accentColor, TextAlignmentOptions.TopLeft, 120, 168, 90, 100, true);
            var qText = ui.Text(header, "QuestionText", "質問文", 48, c.textColor, TextAlignmentOptions.BottomLeft, 220, 150, 1580, 140);
            var underline = UiFactory.RoundRect(header, "Underline", new Color(1f, 1f, 1f, 0.25f), 1.5f, 220, 300, 1580, 3);
            underline.raycastTarget = false;

            // 9段階の選択肢(1,3,5,7,9 = ピクトグラム、2,4,6,8 = 間の点)
            // 人形の枠 300x330 → 内側(余白18)が 264x294 で、540x600 の絵と同じ比率(9:10)
            const float slotY = 400f, slotH = 330f, picW = 300f, dotW = 60f;
            float totalW = picW * 5 + dotW * 4;
            float x = (W - totalW) * 0.5f;
            var slotsRoot = ui.Container("Slots", t);
            var slots = new Object[9];
            for (int v = 1; v <= 9; v++)
            {
                bool isPic = v % 2 == 1;
                float w = isPic ? picW : dotW;
                slots[v - 1] = BuildSlot(slotsRoot, v, isPic, x, slotY, w, slotH, c);
                x += w;
            }

            var confirm = ui.Button(t, "ConfirmButton", "決定", 40, c.accentColor, new Color(0.08f, 0.09f, 0.16f),
                (W - 360f) * 0.5f, 880, 360, 92, 46);
            AttachArt(confirm, ButtonKind.Confirm);
            var confirmGroup = confirm.gameObject.AddComponent<CanvasGroup>();

            UiFactory.Set(view, "axisText", null);
            UiFactory.Set(view, "questionText", qText);
            UiFactory.Set(view, "lowLabel", null);
            UiFactory.Set(view, "highLabel", null);
            UiFactory.SetArray(view, "slots", slots);
            UiFactory.Set(view, "confirmButton", confirm);
            UiFactory.Set(view, "confirmGroup", confirmGroup);
            UiFactory.Set(view, "questionGroup", headerGroup);
        }

        private static SamSlotView BuildSlot(Transform parent, int value, bool isPic,
            float x, float y, float w, float h, GameConfig c)
        {
            var rt = UiFactory.Place(UiFactory.NewRect("Slot" + value, parent), x, y, w, h);

            // 選択時の下地(クリック判定も兼ねる)
            var hlRt = UiFactory.Stretch(UiFactory.NewRect("Highlight", rt), 6f);
            var hl = UiFactory.AddRoundRect(hlRt, new Color(1f, 1f, 1f, 0f), 28f, true);

            var visual = UiFactory.Stretch(UiFactory.NewRect("Visual", rt));
            SamPictogramGraphic pic = null;
            CircleGraphic dot = null;
            Image picImg = null, dotImg = null;
            if (isPic)
            {
                var pRt = UiFactory.Stretch(UiFactory.NewRect("Pictogram", visual), 18f);
                pic = pRt.gameObject.AddComponent<SamPictogramGraphic>();
                pic.raycastTarget = false;
                pic.Set(SamAxis.Valence, (value - 1) / 8f, c.valenceColor);

                // 絵(SamArt に絵があるときだけ表示)
                var iRt = UiFactory.Stretch(UiFactory.NewRect("Picture", visual), 18f);
                picImg = iRt.gameObject.AddComponent<Image>();
                picImg.preserveAspect = true;
                picImg.raycastTarget = false;
                picImg.enabled = false;
            }
            else
            {
                // 間の点は足元寄りに置く(スケッチに合わせて)
                dot = UiFactory.Circle(visual, "Dot", c.valenceColor, (w - 22f) * 0.5f, h * 0.62f, 22f, 22f);

                // 点の絵(丸い点と同じ中心に置く。大きさは SamArt の dotSize)
                const float ds = 48f;
                var dRt = UiFactory.Place(UiFactory.NewRect("DotImage", visual), (w - ds) * 0.5f, h * 0.62f + 11f - ds * 0.5f, ds, ds);
                dotImg = dRt.gameObject.AddComponent<Image>();
                dotImg.preserveAspect = true;
                dotImg.raycastTarget = false;
                dotImg.enabled = false;
            }

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = hl;
            button.transition = Selectable.Transition.None;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;

            var slot = rt.gameObject.AddComponent<SamSlotView>();
            UiFactory.SetInt(slot, "value", value);
            UiFactory.Set(slot, "button", button);
            UiFactory.Set(slot, "visual", visual);
            UiFactory.Set(slot, "pictogram", pic);
            UiFactory.Set(slot, "dot", dot);
            UiFactory.Set(slot, "highlight", hl);
            UiFactory.Set(slot, "pictureImage", picImg);
            UiFactory.Set(slot, "dotImage", dotImg);
            return slot;
        }

        private static void BuildCompose(UiFactory ui, Transform parent, GameConfig c)
        {
            var view = AddScreen<ComposeView>(ui, parent, "Compose", GameScreen.Composing);
            var t = view.transform;
            var msg = ui.Text(t, "Message", "あなたの曲を組み立てています", 48, c.textColor, TextAlignmentOptions.Center, 0, 440, W, 80, true);
            var track = UiFactory.RoundRect(t, "ProgressTrack", c.inactiveColor, 6, (W - 800f) * 0.5f, 560, 800, 12);
            var fillRt = UiFactory.NewRect("Fill", track.transform);
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            UiFactory.AddRoundRect(fillRt, c.accentColor, 6);

            UiFactory.Set(view, "messageText", msg);
            UiFactory.Set(view, "progressFill", fillRt);
        }

        private static void BuildResult(UiFactory ui, Transform parent, GameConfig c, ShareConfig shareConfig)
        {
            var view = AddScreen<ResultView>(ui, parent, "Result", GameScreen.Result);
            var t = view.transform;
            var dark = new Color(0.08f, 0.09f, 0.16f);
            var sub = new Color(1f, 1f, 1f, 0.12f);
            var title = ui.Text(t, "TitleText", "あなただけの曲ができました", 60, c.textColor, TextAlignmentOptions.Center, 0, 210, W, 100, true);
            var detail = ui.Text(t, "DetailText", "", 28, c.subTextColor, TextAlignmentOptions.Center, 0, 320, W, 50);
            var play = ui.Button(t, "PlayButton", "▶  曲を聴く", 44, c.accentColor, dark, (W - 460f) * 0.5f, 400, 460, 120, 60);
            AttachArt(play, ButtonKind.Play);
            var playLabel = play.GetComponentInChildren<TextMeshProUGUI>();

            BuildFitRating(ui, t, c);
            var restart = ui.Button(t, "RestartButton", "もう一度遊ぶ", 30, sub, c.textColor, (W - 320f) * 0.5f, 820, 320, 76, 38);
            AttachArt(restart, ButtonKind.Restart);

            UiFactory.Set(view, "titleText", title);
            UiFactory.Set(view, "detailText", detail);
            UiFactory.Set(view, "playButton", play);
            UiFactory.Set(view, "playLabel", playLabel);
            UiFactory.Set(view, "restartButton", restart);

            BuildShareQr(ui, t, c, shareConfig);
            BuildEmotionSummary(ui, t, c);
        }

        /// <summary>「この曲は、いまの気持ちに合っていましたか？」の5段階(結果画面の中央)</summary>
        private static void BuildFitRating(UiFactory ui, Transform parent, GameConfig c)
        {
            var area = ui.Container("FitRating", parent);
            var view = area.gameObject.AddComponent<FitRatingView>();
            var question = ui.Text(area, "Question", "", 28, c.textColor, TextAlignmentOptions.Center, 0, 575, W, 44);
            // 星5つ。押せる範囲は 104x104、星の見た目の大きさは UiArt の starSize(初期 80)
            const float cell = 104f, gap = 16f, starDefault = 80f;
            float x0 = (W - (cell * 5 + gap * 4)) * 0.5f;
            var buttons = new Object[5];
            var visuals = new Object[5];
            var images = new Object[5];
            var shapes = new Object[5];
            for (int i = 0; i < 5; i++)
            {
                var cellRt = UiFactory.Place(UiFactory.NewRect("Rate" + (i + 1), area), x0 + i * (cell + gap), 626, cell, cell);
                var hit = cellRt.gameObject.AddComponent<Image>();
                hit.color = new Color(1f, 1f, 1f, 0f); // 透明な押せる範囲
                var b = cellRt.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = hit;
                b.navigation = new Navigation { mode = Navigation.Mode.None };

                var vis = UiFactory.NewRect("Star", cellRt);
                vis.anchorMin = vis.anchorMax = new Vector2(0.5f, 0.5f);
                vis.pivot = new Vector2(0.5f, 0.5f);
                vis.anchoredPosition = Vector2.zero;
                vis.sizeDelta = new Vector2(starDefault, starDefault);

                var shapeRt = UiFactory.Stretch(UiFactory.NewRect("Shape", vis));
                var shape = shapeRt.gameObject.AddComponent<StarGraphic>();
                shape.raycastTarget = false;
                shape.color = new Color(1f, 1f, 1f, 0.18f);

                var imgRt = UiFactory.Stretch(UiFactory.NewRect("Image", vis));
                var img = imgRt.gameObject.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.enabled = false;

                buttons[i] = b;
                visuals[i] = vis;
                images[i] = img;
                shapes[i] = shape;
            }
            var thanks = ui.Text(area, "Thanks", "", 24, c.accentColor, TextAlignmentOptions.Center, 0, 738, W, 40, true);
            UiFactory.SetArray(view, "buttons", buttons);
            UiFactory.SetArray(view, "starVisuals", visuals);
            UiFactory.SetArray(view, "starImages", images);
            UiFactory.SetArray(view, "starShapes", shapes);
            UiFactory.Set(view, "questionText", question);
            UiFactory.Set(view, "thanksText", thanks);
        }

        /// <summary>推定した気持ちを3つの値で(結果画面の左側。言葉+短いバー。数字は出さない)</summary>
        private static void BuildEmotionSummary(UiFactory ui, Transform parent, GameConfig c)
        {
            var area = ui.Container("EmotionSummary", parent);
            var view = area.gameObject.AddComponent<EmotionSummaryView>();
            const float px = 80f, py = 330f, pw = 380f, ph = 430f;
            var panel = UiFactory.RoundRect(area, "Panel", new Color(1f, 1f, 1f, 0.05f), 28f, px, py, pw, ph);
            var pt = panel.transform;
            ui.Text(pt, "Title", "いまの気持ち", 26, c.textColor, TextAlignmentOptions.Center, 0, 26, pw, 40, true);

            var axes = new[] { SamAxis.Valence, SamAxis.Arousal, SamAxis.Dominance };
            string[] names = { "快さ", "高ぶり", "強さ" };
            string[] lows = { "沈んだ", "落ち着いた", "ひかえめ" };
            string[] highs = { "晴れやか", "高ぶった", "力強い" };
            const float trackX = 40f, trackW = pw - 80f;
            var rowsProp = new List<(RectTransform track, RectTransform marker, SamAxis axis)>();
            for (int i = 0; i < 3; i++)
            {
                float y = 96f + i * 108f;
                var color = c.GetAxisColor(axes[i]);
                ui.Text(pt, names[i], names[i], 22, c.subTextColor, TextAlignmentOptions.Center, 0, y, pw, 30);
                var track = UiFactory.RoundRect(pt, names[i] + "Track", c.inactiveColor, 4f, trackX, y + 42f, trackW, 8f);
                UiFactory.RoundRect(track.transform, "Center", new Color(1f, 1f, 1f, 0.25f), 1f, trackW * 0.5f - 1f, -6f, 2f, 20f);
                var marker = UiFactory.Circle(track.transform, "Marker", color, 0f, 0f, 26f, 26f);
                var mrt = marker.rectTransform;
                mrt.anchorMin = mrt.anchorMax = new Vector2(0f, 0.5f);
                mrt.pivot = new Vector2(0.5f, 0.5f);
                mrt.anchoredPosition = new Vector2(trackW * 0.5f, 0f);
                ui.Text(pt, names[i] + "Low", lows[i], 18, c.subTextColor, TextAlignmentOptions.Left, trackX, y + 62f, trackW * 0.5f, 28);
                ui.Text(pt, names[i] + "High", highs[i], 18, c.subTextColor, TextAlignmentOptions.Right, trackX + trackW * 0.5f, y + 62f, trackW * 0.5f, 28);
                rowsProp.Add(((RectTransform)track.transform, mrt, axes[i]));
            }

            UiFactory.Set(view, "panel", panel.gameObject);
            var so = new SerializedObject(view);
            var arr = so.FindProperty("rows");
            arr.arraySize = rowsProp.Count;
            for (int i = 0; i < rowsProp.Count; i++)
            {
                var el = arr.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("axis").enumValueIndex = (int)rowsProp[i].axis;
                el.FindPropertyRelative("track").objectReferenceValue = rowsProp[i].track;
                el.FindPropertyRelative("marker").objectReferenceValue = rowsProp[i].marker;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>質問の前に、キャラクターが遊び方を説明する画面</summary>
        private static void BuildIntro(UiFactory ui, Transform parent, GameConfig c, DialogueConfig dialogue)
        {
            var view = AddScreen<IntroView>(ui, parent, "Intro", GameScreen.Intro);
            var t = view.transform;

            // どこをクリックしても進む(透明な全画面ボタン)
            var hit = UiFactory.RoundRect(t, "AdvanceArea", new Color(0f, 0f, 0f, 0f), 0f, 0, 0, W, H, true);
            var advance = hit.gameObject.AddComponent<Button>();
            advance.transition = Selectable.Transition.None;
            var nav = advance.navigation;
            nav.mode = Navigation.Mode.None;
            advance.navigation = nav;

            // キャラクター(絵が未設定の間は仮の図形)
            const float figW = 360f, figH = 420f, figY = 150f;
            var figRt = UiFactory.Place(UiFactory.NewRect("PlaceholderFigure", t), (W - figW) * 0.5f, figY, figW, figH);
            var fig = figRt.gameObject.AddComponent<SamPictogramGraphic>();
            fig.raycastTarget = false;
            fig.Set(SamAxis.Valence, 0.8f, c.accentColor);
            var imgRt = UiFactory.Place(UiFactory.NewRect("CharacterImage", t), (W - 520f) * 0.5f, 60f, 520f, 560f);
            var img = imgRt.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = false;

            // 台詞の枠・名前・本文
            var box = UiFactory.RoundRect(t, "TextBox", new Color(0.06f, 0.07f, 0.13f, 0.86f), 28f, 210, 640, 1500, 300);
            var plate = UiFactory.RoundRect(t, "NamePlate", c.accentColor, 20f, 250, 608, 280, 64);
            var name = ui.Text(plate.transform, "Name", "", 28, new Color(0.08f, 0.09f, 0.16f), TextAlignmentOptions.Center, 0, 0, 280, 64, true);
            UiFactory.Stretch(name.rectTransform);
            var body = ui.Text(box.transform, "Body", "", 38, c.textColor, TextAlignmentOptions.TopLeft, 60, 70, 1380, 200);
            var mark = ui.Text(box.transform, "AdvanceMark", "▼", 28, c.accentColor, TextAlignmentOptions.Center, 1420, 240, 40, 40);
            AttachPanel(box, PanelKind.DialogBox, body);
            AttachPanel(plate, PanelKind.NamePlate, name);

            var skip = ui.Button(t, "SkipButton", "スキップ", 26, new Color(1f, 1f, 1f, 0.12f), c.textColor, W - 260, 40, 200, 64, 32);
            AttachArt(skip, ButtonKind.Skip);

            UiFactory.Set(view, "dialogue", dialogue);
            UiFactory.Set(view, "advanceButton", advance);
            UiFactory.Set(view, "skipButton", skip);
            UiFactory.Set(view, "bodyText", body);
            UiFactory.Set(view, "nameText", name);
            UiFactory.Set(view, "namePlate", plate.gameObject);
            UiFactory.Set(view, "advanceMark", mark);
            UiFactory.Set(view, "characterImage", img);
            UiFactory.Set(view, "placeholderFigure", figRt);
        }

        /// <summary>完成した曲をスマホで受け取るためのQRコード(右側。結果画面に入ると自動で出る)</summary>
        private static void BuildShareQr(UiFactory ui, Transform parent, GameConfig c, ShareConfig shareConfig)
        {
            var area = ui.Container("ShareQr", parent);
            var view = area.gameObject.AddComponent<QrCodeView>();

            const float cardW = 340f, cardH = 430f, qrSize = 270f;
            float cardX = W - cardW - 80f, cardY = 330f;
            var card = UiFactory.RoundRect(area, "Card", Color.white, 28f, cardX, cardY, cardW, cardH);
            var qrRt = UiFactory.Place(UiFactory.NewRect("Qr", card.transform), (cardW - qrSize) * 0.5f, 28f, qrSize, qrSize);
            var qr = qrRt.gameObject.AddComponent<RawImage>();
            qr.raycastTarget = false;
            var caption = ui.Text(card.transform, "Caption", shareConfig != null ? shareConfig.qrCaption : "", 22,
                new Color(0.1f, 0.1f, 0.18f), TextAlignmentOptions.Center, 10f, 28f + qrSize + 14f, cardW - 20f, 90f, true);
            var preparing = ui.Text(card.transform, "Preparing", "", 24, new Color(0.35f, 0.35f, 0.45f),
                TextAlignmentOptions.Center, (cardW - qrSize) * 0.5f, 28f, qrSize, qrSize);
            var hint = ui.Text(area, "Hint", "", 18, c.subTextColor, TextAlignmentOptions.Top, cardX - 60f, cardY + cardH + 16f, cardW + 120f, 60f);

            // 画面の右端を基準にする(Game ビューが16:9より細くても画面外に出ないように)
            AnchorRight((RectTransform)card.transform);
            AnchorRight(hint.rectTransform);

            UiFactory.Set(view, "config", shareConfig);
            UiFactory.Set(view, "card", card.gameObject);
            UiFactory.Set(view, "qrImage", qr);
            UiFactory.Set(view, "captionText", caption);
            UiFactory.Set(view, "preparingLabel", preparing);
            UiFactory.Set(view, "hintText", hint);
        }

        /// <summary>左上基準で置いた要素を、見た目の位置はそのままに右上基準へ付け替える</summary>
        private static void AnchorRight(RectTransform rt)
        {
            Vector2 pos = rt.anchoredPosition;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(pos.x - W, pos.y);
        }

        private static void BuildHud(UiFactory ui, Transform canvas, GameConfig c, QuestionDatabase db)
        {
            var hud = AddScreen<HudView>(ui, canvas, "HUD", GameScreen.Question | GameScreen.Composing | GameScreen.Result);
            var t = hud.transform;

            // ---- 音符バー(上部) ----
            var root = ui.Container("NoteProgress", t);
            var view = root.gameObject.AddComponent<NoteProgressView>();
            const float barX = 150f, barY = 66f, barW = 1650f, barH = 22f;
            UiFactory.RoundRect(root, "Track", c.inactiveColor, barH * 0.5f, barX, barY, barW, barH);
            var barRt = UiFactory.Place(UiFactory.NewRect("Bar", root), barX, barY, barW, barH);
            var bar = barRt.gameObject.AddComponent<NoteBarGraphic>();
            bar.raycastTarget = false;
            bar.SetSegmentCount(Mathf.Max(1, db.Count));

            // 音符(バーの先端を進む)
            var note = ui.Text(root, "Note", "♪", 64, c.textColor, TextAlignmentOptions.Center, barX - 40f, barY - 62f, 80, 80, true);
            note.textWrappingMode = TextWrappingModes.NoWrap;

            UiFactory.Set(view, "bar", bar);
            UiFactory.Set(view, "note", note.rectTransform);
        }
    }
}
