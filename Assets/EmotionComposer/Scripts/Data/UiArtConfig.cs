using System;
using EmotionComposer.Core;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>ボタンの種類(UiArtConfig の絵を選ぶため)。</summary>
    public enum ButtonKind
    {
        Start = 0,
        Confirm = 1,
        Play = 2,
        Restart = 3,
        Skip = 4,
    }

    /// <summary>会話画面の枠の種類(UiArtConfig の絵を選ぶため)。</summary>
    public enum PanelKind
    {
        DialogBox = 0,
        NamePlate = 1,
    }

    /// <summary>文字(または枠)の位置のずれと大きさ</summary>
    [Serializable]
    public sealed class TextPlace
    {
        [Tooltip("位置のずれ(px)。+X で右、+Y で上")]
        public Vector2 offset = Vector2.zero;
        [Tooltip("大きさの倍率")]
        [Range(0.5f, 2f)] public float size = 1f;
        [Tooltip("行と行の上下の間隔を足す量(文字の高さの %)。0 で元のまま、+ で広く、- で狭く。下の「全体の行間」に足される")]
        [Range(-50f, 100f)] public float lineSpacing = 0f;
    }

    /// <summary>1つの場面の文字の色。元の色の役割(本文・補足・強調)ごとに置きかえる</summary>
    [Serializable]
    public sealed class ScreenTextColors
    {
        [Tooltip("この場面の文字の色を変える")]
        public bool change;
        [Tooltip("本文(質問文・台詞・見出しなど)")]
        public Color main = new Color(0.95f, 0.96f, 1f, 1f);
        [Tooltip("補足(説明文・小さいラベル・ヒントなど)")]
        public Color sub = new Color(0.70f, 0.74f, 0.85f, 1f);
        [Tooltip("強調(Q の文字・▼・お礼の言葉など)")]
        public Color accent = new Color(1f, 0.78f, 0.35f, 1f);
    }

    /// <summary>回答したときに飛ぶ音符の行き先</summary>
    public enum FlyTarget
    {
        [InspectorName("バーの音符(♪)")] BarNote,
        [InspectorName("バーの中(新しい区切り)")] BarSegment,
        [InspectorName("バーの先端")] BarTip,
    }

    /// <summary>進捗の音符の色の決め方</summary>
    public enum NoteColorMode
    {
        [InspectorName("固定の色")] Fixed,
        [InspectorName("最後に答えた色")] LatestAnswer,
    }

    /// <summary>
    /// 画面の部品に使う絵(背景・ボタン・評価の星・進捗の音符)。空欄はプログラムで描いた形を使う。
    /// Assets/EmotionComposer/Art/UI に決まった名前で画像を置くと自動で割り当てられる
    /// (bg_title.png、btn_start.png、star_on.png など)。
    /// </summary>
    [CreateAssetMenu(fileName = "UiArt", menuName = "EmotionComposer/UI Art")]
    public sealed class UiArtConfig : ScriptableObject
    {
        [Header("マウスのキラキラ")]
        [Tooltip("マウスを動かすと、カーソルの後ろにキラキラが出る")]
        public bool cursorSparkle = true;
        [Tooltip("キラキラの絵(白っぽい絵がおすすめ。色は下の色で付く)。空なら4つの角の星をプログラムで描く")]
        public Sprite cursorSparkleSprite;
        [Tooltip("キラキラの色(この中からランダム)")]
        public Color[] cursorSparkleColors =
        {
            new Color(1f, 1f, 1f, 1f),
            new Color(1f, 0.93f, 0.6f, 1f),
            new Color(0.7f, 0.88f, 1f, 1f),
        };
        [Tooltip("キラキラの大きさ(最小〜最大。1920×1080 の画面でのピクセル)")]
        public Vector2 cursorSparkleSize = new Vector2(14f, 34f);
        [Tooltip("マウスがこの距離(ピクセル)動くごとに1つ出す。小さいほどたくさん出る")]
        [Min(2f)] public float cursorSparkleSpacing = 16f;
        [Tooltip("1つのキラキラが消えるまでの秒数")]
        [Min(0.1f)] public float cursorSparkleLifetime = 0.7f;
        [Tooltip("カーソルからのばらつき(ピクセル)")]
        [Min(0f)] public float cursorSparkleSpread = 10f;
        [Tooltip("キラキラが流れる速さ(ピクセル/秒)")]
        [Min(0f)] public float cursorSparkleDrift = 40f;
        [Tooltip("同時に出せる数の上限")]
        [Range(5, 200)] public int cursorSparkleMax = 60;

        [Serializable]
        public sealed class ButtonArt
        {
            [Tooltip("ふだんの絵。空ならプログラムで描いたボタン")]
            public Sprite normal;
            [Tooltip("マウスを乗せたときの絵(なくてもよい。空なら少し明るくする)")]
            public Sprite hover;
            [Tooltip("押している間の絵(なくてもよい。空なら少し暗くする)")]
            public Sprite pressed;
            [Tooltip("絵の中に文字を描いたときは ON(ゲーム側の文字を隠す)")]
            public bool hideLabel;
            [Tooltip("ボタン全体(絵と文字)の大きさの倍率")]
            [Range(0.5f, 2f)] public float size = 1f;
            [Tooltip("ボタンの文字だけの位置のずれ(px)。+X で右、+Y で上")]
            public Vector2 labelOffset = Vector2.zero;
            [Tooltip("ボタンの文字だけの大きさの倍率")]
            [Range(0.5f, 2f)] public float labelSize = 1f;
            [Tooltip("ボタンの文字の色を変える")]
            public bool changeLabelColor;
            public Color labelColor = Color.white;
        }

        [Header("背景(1920x1080)。空の画面は「共通」、それも空ならプログラムのグラデーション")]
        public Sprite backgroundCommon;
        public Sprite backgroundTitle;
        public Sprite backgroundIntro;
        public Sprite backgroundQuestion;
        public Sprite backgroundComposing;
        public Sprite backgroundResult;
        [Tooltip("画面が変わるときに背景を切り替える時間(秒)")]
        [Range(0f, 2f)] public float backgroundFade = 0.5f;

        [Header("ボタン(絵の大きさの目安は各ボタンの説明を参照)")]
        [Tooltip("タイトルの「はじめる」 420x110")]
        public ButtonArt startButton = new ButtonArt();
        [Tooltip("質問の「決定」 360x92")]
        public ButtonArt confirmButton = new ButtonArt();
        [Tooltip("結果の「曲を聴く」 460x120")]
        public ButtonArt playButton = new ButtonArt();
        [Tooltip("曲を流している間の「止める」 460x120(空なら「曲を聴く」の絵のまま)")]
        public ButtonArt stopButton = new ButtonArt();
        [Tooltip("結果の「もう一度遊ぶ」 320x76")]
        public ButtonArt restartButton = new ButtonArt();
        [Tooltip("会話の「スキップ」 200x64")]
        public ButtonArt skipButton = new ButtonArt();

        [Header("会話の枠")]
        [Tooltip("台詞の枠 1500x300(推奨 3000x600 の透明PNG)。空ならプログラムで描いた枠")]
        public Sprite dialogBox;
        [Tooltip("名前の札 280x64(推奨 560x128 の透明PNG)。空ならプログラムで描いた札")]
        public Sprite namePlate;
        [Tooltip("絵に合わせて文字の色を変える(ON のときだけ下の色を使う)")]
        public bool overrideTextColors;
        [Tooltip("台詞の文字の色")]
        public Color bodyTextColor = new Color(0.96f, 0.96f, 0.98f, 1f);
        [Tooltip("名前の文字の色")]
        public Color nameTextColor = new Color(0.08f, 0.09f, 0.16f, 1f);

        [Header("評価の星")]
        [Tooltip("ついている星(推奨 160x160 の透明PNG)。空ならプログラムで描いた星")]
        public Sprite starOn;
        [Tooltip("ついていない星(推奨 160x160 の透明PNG)。空なら「ついている星」を薄くして使う")]
        public Sprite starOff;
        [Tooltip("星の表示サイズ(px、1920x1080 基準)")]
        [Range(40f, 110f)] public float starSize = 80f;
        [Tooltip("ついている星にアクセント色を掛ける(白一色で描いた星のときに ON)")]
        public bool tintStars;

        [Header("タイトル画像(タイトル画面の文字の代わり)")]
        [Tooltip("タイトルの絵。入れるとタイトルの文字は消える。Art/UI に title.png を置くと自動で入る")]
        public Sprite titleImage;
        [Tooltip("絵の大きさの倍率(1 で画像のピクセル数そのまま。1920x1080 基準)")]
        [Range(0.1f, 3f)] public float titleImageScale = 1f;
        [Tooltip("絵の位置のずれ(px。元のタイトルの文字の中心から)。+X で右、+Y で上")]
        public Vector2 titleImageOffset = Vector2.zero;
        [Tooltip("ふわふわ上下に揺れる幅(px)。0 で揺れない")]
        [Range(0f, 30f)] public float titleImageBob = 6f;
        [Tooltip("下の説明文(9つの質問に答えると…)も消す")]
        public bool hideTitleSubtitle;

        [Header("回答したときに音符が飛んでいく演出")]
        [Tooltip("回答したとき、選んだイラストから音符がはねて上のバーまで飛び、着いたらバーが伸びる")]
        public bool flyNoteOnAnswer = true;
        [Tooltip("最初にその場ではねる高さ(px)")]
        [Range(0f, 200f)] public float flyHopHeight = 60f;
        [Tooltip("最初にはねる時間(秒)")]
        [Range(0.05f, 1f)] public float flyHopTime = 0.22f;
        [Tooltip("バーまで飛ぶ時間(秒)")]
        [Range(0.2f, 2f)] public float flyTime = 0.6f;
        [Tooltip("飛ぶときの山の高さ(px)")]
        [Range(0f, 500f)] public float flyArcHeight = 180f;
        [Tooltip("飛ぶ音符の大きさ(バーの音符に対する倍率)")]
        [Range(0.3f, 3f)] public float flyNoteScale = 1.2f;
        [Tooltip("飛ぶ音符を、選んだ答えの色にする(OFF なら進捗の音符と同じ色)。下の専用の絵には、Tint Fly Sprite が ON のときだけ色を付ける")]
        public bool flyNoteAnswerColor = true;
        [Tooltip("飛んでいく先")]
        public FlyTarget flyTarget = FlyTarget.BarNote;
        [HideInInspector] public bool flyIntoBar = true; // 古い設定(使っていない)
        [Tooltip("最初にその場で弾む回数(だんだん小さくなる)")]
        [Range(1, 4)] public int flyHopCount = 2;
        [Tooltip("弾むときのつぶれ・のびの強さ(0 でつぶれない)")]
        [Range(0f, 0.6f)] public float flySquash = 0.3f;
        [Tooltip("着いたときにバーの音符が弾む強さ")]
        [Range(0f, 2f)] public float flyArrivePunch = 0.6f;
        [Tooltip("バーに入るときに小さくなって消える時間(秒)")]
        [Range(0.05f, 1f)] public float flyAbsorbTime = 0.25f;
        [Tooltip("質問の種類ごとの、飛ぶ絵。Art/UI に fly_valence.png / fly_arousal.png / fly_dominance.png を置くと自動で入る。空なら進捗の音符と同じ")]
        public Sprite flyValence;
        public Sprite flyArousal;
        public Sprite flyDominance;
        [Tooltip("何問目かごとの、飛ぶ絵(上の種類ごとの絵より優先)。Art/UI に fly_1.png 〜 fly_9.png を置くと自動で入る")]
        public Sprite[] flyByQuestion = new Sprite[0];
        [Tooltip("専用の絵にも答えの色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintFlySprite;

        /// <summary>その回答で飛ばす絵(なければ null = 進捗の音符と同じ)</summary>
        public Sprite GetFlySprite(int questionIndex, EmotionComposer.Emotion.SamAxis axis)
        {
            if (flyByQuestion != null && questionIndex >= 0 && questionIndex < flyByQuestion.Length && flyByQuestion[questionIndex] != null)
                return flyByQuestion[questionIndex];
            switch (axis)
            {
                case EmotionComposer.Emotion.SamAxis.Valence: return flyValence;
                case EmotionComposer.Emotion.SamAxis.Arousal: return flyArousal;
                case EmotionComposer.Emotion.SamAxis.Dominance: return flyDominance;
            }
            return null;
        }

        [Header("結果画面の、気持ちを示すバーの印")]
        [Tooltip("バーの上を動く印の絵(3本共通)。Art/UI に summary_marker.png を置くと自動で入る。空なら丸")]
        public Sprite summaryMarker;
        [Tooltip("本ごとの印の絵(共通の絵より優先)。summary_marker_valence.png など")]
        public Sprite summaryMarkerValence;
        public Sprite summaryMarkerArousal;
        public Sprite summaryMarkerDominance;
        [Tooltip("印の大きさ(px)")]
        public Vector2 summaryMarkerSize = new Vector2(48f, 48f);
        [Tooltip("印の位置のずれ(px)。+Y で上")]
        public Vector2 summaryMarkerOffset = Vector2.zero;
        [Tooltip("絵に軸の色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintSummaryMarker;

        public Sprite GetSummaryMarker(EmotionComposer.Emotion.SamAxis axis)
        {
            Sprite s = null;
            switch (axis)
            {
                case EmotionComposer.Emotion.SamAxis.Valence: s = summaryMarkerValence; break;
                case EmotionComposer.Emotion.SamAxis.Arousal: s = summaryMarkerArousal; break;
                case EmotionComposer.Emotion.SamAxis.Dominance: s = summaryMarkerDominance; break;
            }
            return s != null ? s : summaryMarker;
        }

        [Header("曲を組み立てている画面のモーン(パラパラ漫画)")]
        [Tooltip("順番に切り替えて表示する絵。Art/UI に composing_1.png, composing_2.png ... と置くと自動で入る。空なら何も出さない")]
        public Sprite[] composingFrames = new Sprite[0];
        [Tooltip("1秒に何枚切り替えるか")]
        [Range(0.5f, 24f)] public float composingFps = 4f;
        [Tooltip("絵の大きさ(縦横の px、1920x1080 基準)。絵の縦横比は保たれる")]
        public Vector2 composingSize = new Vector2(420f, 420f);
        [Tooltip("絵の位置(画面の中心からのずれ px)。+X で右、+Y で上。初期値はメッセージの上")]
        public Vector2 composingOffset = new Vector2(0f, 270f);
        [Tooltip("ふわふわ上下に揺れる幅(px)。0 で揺れない")]
        [Range(0f, 40f)] public float composingBob = 8f;
        [Tooltip("揺れの速さ(1秒あたりの往復回数)")]
        [Range(0f, 3f)] public float composingBobSpeed = 0.6f;

        [Header("フォント(.ttf / .otf。空ならいまの Noto Sans JP)")]
        [Tooltip("ゲーム内のほぼすべての文字に使うフォント。Art/Fonts に main.ttf (または main.otf) を置くと自動で入る")]
        public Font mainFont;
        [Tooltip("フォントを変えたときの文字の大きさの倍率(フォントによって見た目の大きさが違うため)")]
        [Range(0.5f, 1.5f)] public float mainFontScale = 1f;
        [Tooltip("モーンの名前だけに使うフォント。空なら上のフォント。Art/Fonts に name.ttf (または name.otf) を置くと自動で入る")]
        public Font nameFont;
        [Range(0.5f, 1.5f)] public float nameFontScale = 1f;
        [Tooltip("モーンの名前の色を変える(名前の札の絵の有無にかかわらず)")]
        public bool overrideNameColor;
        [Tooltip("すべての文字の、行と行の上下の間隔を足す量(文字の高さの %)。0 で元のまま、+ で広く、- で狭く")]
        [Range(-50f, 100f)] public float lineSpacing = 0f;
        public Color nameColor = new Color(0.08f, 0.09f, 0.16f, 1f);

        [Header("文字の位置と大きさ。位置は px(1920x1080 基準)で +X が右、+Y が上")]
        public TextPlace titleTitle = new TextPlace();
        public TextPlace titleSubtitle = new TextPlace();
        [Tooltip("会話の枠(中の台詞・▼ もいっしょに動く)。大きさは枠ごと拡大")]
        public TextPlace introDialogBox = new TextPlace();
        [Tooltip("名前の札(中の名前もいっしょに動く)。大きさは札ごと拡大")]
        public TextPlace introNamePlate = new TextPlace();
        [Tooltip("台詞の文字だけ(枠は動かない)")]
        public TextPlace introBody = new TextPlace();
        [Tooltip("台詞の右下の ▼ だけ")]
        public TextPlace introAdvanceMark = new TextPlace();
        [Tooltip("名前の文字だけ(札の中での位置)")]
        public TextPlace introName = new TextPlace();
        public TextPlace questionText = new TextPlace();
        [Tooltip("質問の前の「Q」")]
        public TextPlace questionMark = new TextPlace();
        [Tooltip("「あなたの曲を組み立てています」")]
        public TextPlace composingMessage = new TextPlace();
        [Tooltip("「あなただけの曲ができました」")]
        public TextPlace resultTitle = new TextPlace();
        [Tooltip("見出しの下の説明(キー・テンポなど)")]
        public TextPlace resultDetail = new TextPlace();
        [Tooltip("星の評価の質問")]
        public TextPlace resultRatingQuestion = new TextPlace();
        [Tooltip("評価のあとのお礼")]
        public TextPlace resultThanks = new TextPlace();
        [Tooltip("QRコードの下の説明")]
        public TextPlace resultQrCaption = new TextPlace();
        [Tooltip("QRカードの下のヒント")]
        public TextPlace resultQrHint = new TextPlace();
        [Tooltip("QRカードの上の文(展示中のみ使えます など)")]
        public TextPlace resultQrTopNote = new TextPlace();
        [Tooltip("左の「いまの気持ち」の枠ごと(中の文字とバーもいっしょに動く。大きさは枠ごと拡大)")]
        public TextPlace resultSummaryPanel = new TextPlace();
        [Tooltip("「いまの気持ち」の見出し")]
        public TextPlace resultSummaryTitle = new TextPlace();
        [Tooltip("「快さ」「高ぶり」「強さ」の文字(3つまとめて)")]
        public TextPlace resultSummaryAxisNames = new TextPlace();
        [Tooltip("バーの両端の言葉(沈んだ/晴れやか など、6つまとめて)")]
        public TextPlace resultSummaryEndLabels = new TextPlace();
        [Tooltip("星の評価のまとまりごと(質問・星・お礼がいっしょに動く。大きさはまとめて拡大)")]
        public TextPlace resultRatingArea = new TextPlace();
        [Tooltip("右のQRコードのまとまりごと(カード・説明・ヒントがいっしょに動く。大きさはまとめて拡大)")]
        public TextPlace resultQrArea = new TextPlace();

        [Header("文字の色(場面ごと)。「変える」を ON にした場面だけ変わる。透明度は元のまま")]
        public ScreenTextColors titleTextColors = new ScreenTextColors();
        public ScreenTextColors introTextColors = new ScreenTextColors();
        public ScreenTextColors questionTextColors = new ScreenTextColors();
        public ScreenTextColors composingTextColors = new ScreenTextColors();
        public ScreenTextColors resultTextColors = new ScreenTextColors();

        /// <summary>場面ごとの文字の色(変えない設定なら null)</summary>
        public ScreenTextColors GetTextColors(GameScreen screen)
        {
            ScreenTextColors c;
            switch (screen)
            {
                case GameScreen.Title: c = titleTextColors; break;
                case GameScreen.Intro: c = introTextColors; break;
                case GameScreen.Question: c = questionTextColors; break;
                case GameScreen.Composing: c = composingTextColors; break;
                case GameScreen.Result: c = resultTextColors; break;
                default: c = null; break;
            }
            return c != null && c.change ? c : null;
        }

        [Header("進捗の音符バー(画面上部)")]
        [Tooltip("バーの先端を進む音符の絵(推奨 160x160 の透明PNG)。空なら下の文字(♪)で表示")]
        public Sprite noteSprite;
        [Tooltip("質問の種類ごとの、バーの音符の絵(今の質問に合わせて変わる。上の絵より優先)。Art/UI に bar_note_valence.png などを置くと自動で入る")]
        public Sprite noteSpriteValence;
        public Sprite noteSpriteArousal;
        public Sprite noteSpriteDominance;
        [Tooltip("何問目かごとの、バーの音符の絵(種類ごとの絵より優先)。Art/UI に bar_note_1.png 〜 bar_note_9.png を置くと自動で入る")]
        public Sprite[] noteSpriteByQuestion = new Sprite[0];

        /// <summary>今の質問のときの、バーの音符の絵(なければ共通の絵。それもなければ null = 文字の♪)</summary>
        public Sprite GetNoteSprite(int questionIndex, EmotionComposer.Emotion.SamAxis axis, bool hasQuestion)
        {
            if (hasQuestion)
            {
                if (noteSpriteByQuestion != null && questionIndex >= 0 && questionIndex < noteSpriteByQuestion.Length && noteSpriteByQuestion[questionIndex] != null)
                    return noteSpriteByQuestion[questionIndex];
                Sprite s = null;
                switch (axis)
                {
                    case EmotionComposer.Emotion.SamAxis.Valence: s = noteSpriteValence; break;
                    case EmotionComposer.Emotion.SamAxis.Arousal: s = noteSpriteArousal; break;
                    case EmotionComposer.Emotion.SamAxis.Dominance: s = noteSpriteDominance; break;
                }
                if (s != null) return s;
            }
            return noteSprite;
        }
        [Tooltip("絵がないときに使う文字。♪ ♫ ♬ ♩ など")]
        public string noteGlyph = "♪";
        [Tooltip("音符の表示サイズ(px、1920x1080 基準)")]
        [Range(30f, 200f)] public float noteSize = 80f;
        [Tooltip("音符の位置のずれ(px)。+X で右、+Y で上")]
        public Vector2 noteOffset = Vector2.zero;
        [Tooltip("音符の色の決め方")]
        public NoteColorMode noteColorMode = NoteColorMode.Fixed;
        [Tooltip("音符の色(「固定の色」のとき)")]
        public Color noteColor = new Color(0.95f, 0.96f, 1f, 1f);
        [Tooltip("音符の絵にも色を掛ける(白一色で描いた絵のときに ON。OFF なら絵の色のまま)")]
        public bool tintNoteSprite;
        [Tooltip("バーの下地(まだたまっていない部分)の絵。空なら下の色の丸い棒")]
        public Sprite trackSprite;
        [Tooltip("バーの下地の色(絵があるときは絵に掛ける色)")]
        public Color trackColor = new Color(1f, 1f, 1f, 0.07f);
        [Tooltip("たまった部分全体に掛ける色。白のままなら回答ごとの色がそのまま出る(回答ごとの色は GameConfig の「音符バー」で設定)")]
        public Color fillTint = Color.white;

        /// <summary>画面の背景。その画面の絵がなければ共通の絵、それもなければ null。</summary>
        public Sprite GetBackground(GameScreen screen)
        {
            Sprite s = null;
            switch (screen)
            {
                case GameScreen.Title: s = backgroundTitle; break;
                case GameScreen.Intro: s = backgroundIntro; break;
                case GameScreen.Question: s = backgroundQuestion; break;
                case GameScreen.Composing: s = backgroundComposing; break;
                case GameScreen.Result: s = backgroundResult; break;
            }
            return s != null ? s : backgroundCommon;
        }

        public Sprite GetPanel(PanelKind kind) => kind == PanelKind.NamePlate ? namePlate : dialogBox;

        public ButtonArt GetButton(ButtonKind kind)
        {
            switch (kind)
            {
                case ButtonKind.Start: return startButton;
                case ButtonKind.Confirm: return confirmButton;
                case ButtonKind.Play: return playButton;
                case ButtonKind.Restart: return restartButton;
                default: return skipButton;
            }
        }

        /// <summary>曲を流している間の「曲を聴く」ボタンの絵(止める用の絵がなければ通常の絵)。</summary>
        public ButtonArt GetPlayButton(bool playing) =>
            playing && stopButton != null && stopButton.normal != null ? stopButton : playButton;
    }
}
