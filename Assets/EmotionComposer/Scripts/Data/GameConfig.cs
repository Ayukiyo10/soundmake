using EmotionComposer.Emotion;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 画面・演出まわりの調整値をまとめた ScriptableObject。
    /// マジックナンバーはここに出す。
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "EmotionComposer/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("記録(1プレイ1行のCSV)")]
        [Tooltip("回答・推定した気持ち・使った素材・「合っているか」の答えを記録する")]
        public bool logSessions = true;
        [Tooltip("記録ファイルの名前(Application.persistentDataPath/Logs の下)")]
        public string sessionLogFileName = "sessions.csv";

        [Header("フレームレート")]
        [Tooltip("1 = モニターのリフレッシュに合わせる(ちらつき防止)。0 = targetFrameRate に従う")]
        [Range(0, 2)] public int vSyncCount = 1;
        [Tooltip("vSyncCount が 0 のときの目標フレームレート")]
        public int targetFrameRate = 60;

        [Header("配色")]
        public Color backgroundTop = new Color(0.10f, 0.12f, 0.22f);
        public Color backgroundBottom = new Color(0.04f, 0.05f, 0.10f);
        public Color panelColor = new Color(1f, 1f, 1f, 0.025f);
        public Color textColor = new Color(0.95f, 0.96f, 1f);
        public Color subTextColor = new Color(0.70f, 0.74f, 0.85f);
        public Color accentColor = new Color(1f, 0.78f, 0.35f);
        public Color inactiveColor = new Color(1f, 1f, 1f, 0.07f);
        [Tooltip("Valence(快さ)の色")]
        public Color valenceColor = new Color(1f, 0.62f, 0.45f);
        [Tooltip("Arousal(高ぶり)の色")]
        public Color arousalColor = new Color(0.45f, 0.85f, 1f);
        [Tooltip("Dominance(主導感)の色")]
        public Color dominanceColor = new Color(0.72f, 0.60f, 1f);

        [Header("画面遷移")]
        [Tooltip("画面のフェード時間(秒)")]
        [Min(0.01f)] public float screenFadeDuration = 0.35f;
        [Tooltip("作曲演出の長さ(秒)")]
        [Range(5f, 10f)] public float composeDuration = 7f;

        [Header("放置されたらタイトルへ戻る")]
        [Tooltip("マウスやキーに触れられないまま、この秒数がたったらスタート画面に戻る。0 で戻らない(180 = 3分)")]
        [Min(0f)] public float idleReturnSeconds = 180f;
        [Tooltip("放置で戻す画面(作曲中の画面は対象にしない)")]
        public EmotionComposer.Core.GameScreen idleReturnScreens = EmotionComposer.Core.GameScreen.Intro | EmotionComposer.Core.GameScreen.Question;

        [Header("質問画面の「はじめにもどる」ボタン")]
        [Tooltip("質問の途中でスタート画面に戻れるボタンを出す")]
        public bool showQuitButton = true;
        [Tooltip("ボタンの文字")]
        public string quitButtonLabel = "はじめにもどる";
        [Tooltip("1回目に押したときの文字(もう一度押すと戻る)。空なら1回押しただけで戻る")]
        public string quitConfirmLabel = "もう一度押すと\nもどるよ";
        [Tooltip("確認の文字を出しておく秒数")]
        [Min(0.5f)] public float quitConfirmSeconds = 3f;
        [Tooltip("ボタンの位置(画面の左上を 0,0 とした位置。右へ +、下へ -)")]
        public Vector2 quitButtonPosition = new Vector2(1760f, -72f);
        [Tooltip("ボタンの大きさ(「もう一度遊ぶ」ボタンに対する倍率)")]
        [Min(0.1f)] public float quitButtonScale = 0.8f;

        [Header("SAM入力")]
        [Tooltip("質問画面の人形と点の絵(Settings/SamArt.asset)。空欄ならプログラムで描いた人形を使う")]
        public SamArtConfig samArt;
        [Tooltip("画面の部品の絵(評価の星など。Settings/UiArt.asset)。空ならプログラムで描いた形を使う")]
        public UiArtConfig uiArt;

        [Header("BGM(タイトルと会話の画面だけで流す)")]
        [Tooltip("タイトル画面の曲。Assets/EmotionComposer/Audio に bgm_title を置くと自動で入る")]
        public AudioClip titleBgm;
        [Tooltip("会話画面の曲。空ならタイトルの曲を続けて流す(bgm_intro で自動で入る)")]
        public AudioClip introBgm;
        [Tooltip("BGM 全体の音量")]
        [Range(0f, 1f)] public float bgmVolume = 0.6f;
        [Tooltip("タイトルの曲だけの音量の倍率(全体の音量に掛ける。1 でそのまま)")]
        [Range(0f, 3f)] public float titleBgmVolume = 1f;
        [Tooltip("会話の曲だけの音量の倍率(全体の音量に掛ける。1 でそのまま)")]
        [Range(0f, 3f)] public float introBgmVolume = 1f;

        /// <summary>その曲を流すときの音量(全体の音量 × 曲ごとの倍率。最大 1)</summary>
        public float BgmVolumeFor(AudioClip clip)
        {
            float mult = clip != null && clip == introBgm && clip != titleBgm ? introBgmVolume : titleBgmVolume;
            return Mathf.Clamp01(bgmVolume * mult);
        }
        [Tooltip("曲が消えていく時間(秒)。曲の切り替えと、質問に進むとき")]
        [Range(0f, 5f)] public float bgmFadeSeconds = 1.2f;
        [Tooltip("次の曲が入ってくる時間(秒)")]
        [Range(0f, 5f)] public float bgmFadeInSeconds = 1.2f;
        [Tooltip("前の曲が消えてから次の曲が始まるまでの間(秒)")]
        [Range(0f, 3f)] public float bgmGapSeconds = 0.2f;
        [Tooltip("会話の画面でも、タイトルの BGM をそのまま途切れずに流し続ける(ON だと Intro Bgm は使わない)")]
        public bool bgmContinueIntoIntro = false;
        [Tooltip("選択中のピクトグラムの拡大率")]
        public float selectedScale = 1.18f;
        [Tooltip("マウスを乗せたときの拡大率")]
        public float hoverScale = 1.06f;
        [Tooltip("拡大縮小の追従速度")]
        public float scaleLerpSpeed = 14f;
        [Tooltip("選択中の下地の不透明度(リニア色空間では薄めでも明るく見える)")]
        [Range(0f, 1f)] public float selectedHighlightAlpha = 0.12f;
        [Tooltip("マウスを乗せたときの下地の不透明度")]
        [Range(0f, 1f)] public float hoverHighlightAlpha = 0.05f;
        [Tooltip("ピクトグラムの弾み:ばねの硬さ")]
        public float popStiffness = 260f;
        [Tooltip("ピクトグラムの弾み:減衰(大きいほどすぐ収まる)")]
        public float popDamping = 14f;
        [Tooltip("選択したときの弾みの強さ")]
        public float selectPopVelocity = 3.5f;
        [Tooltip("決定したときの弾みの強さ")]
        public float confirmPopVelocity = 8f;
        [Tooltip("決定してから次の問題を出すまでの間(秒)。決定の演出を見せるため")]
        public float nextQuestionDelay = 0.4f;
        [Tooltip("決定直後に次の問題を受け付けるまでの待ち(秒)")]
        public float confirmCooldown = 0.25f;

        [Header("進捗表示")]
        [Tooltip("ゲージの追従時間(秒)。大きいほどゆっくり")]
        public float gaugeSmoothTime = 0.35f;
        [Tooltip("色の切り替え速度")]
        public float colorLerpSpeed = 6f;
        [Tooltip("現在の問題の区切りが点滅する速さ")]
        public float currentPulseSpeed = 3f;
        [Tooltip("曲の構成要素の名前(回答するたびに先頭から点灯)")]
        public string[] layerNames =
        {
            "パッド", "ベース", "ドラム", "メロディ", "アルペジオ",
            "ハイハット", "対旋律", "高音パッド", "仕上げ",
        };

        [Header("音符バー")]
        [Tooltip("Valence の回答(1→9)でたまる色")]
        public Gradient valenceAnswerGradient = MakeGradient(
            new Color(0.36f, 0.50f, 0.95f), new Color(0.78f, 0.74f, 0.92f), new Color(1.00f, 0.66f, 0.32f));
        [Tooltip("Arousal の回答(1→9)でたまる色")]
        public Gradient arousalAnswerGradient = MakeGradient(
            new Color(0.40f, 0.80f, 0.74f), new Color(0.80f, 0.80f, 0.70f), new Color(1.00f, 0.35f, 0.55f));
        [Tooltip("Dominance の回答(1→9)でたまる色")]
        public Gradient dominanceAnswerGradient = MakeGradient(
            new Color(0.80f, 0.86f, 0.96f), new Color(0.70f, 0.62f, 0.95f), new Color(0.50f, 0.28f, 0.92f));
        [Tooltip("バーが伸びるときの追従時間(秒)")]
        public float noteBarSmoothTime = 0.45f;
        [Tooltip("音符がふわふわ揺れる幅(px)")]
        public float noteBobAmplitude = 4f;
        [Tooltip("音符がふわふわ揺れる速さ")]
        public float noteBobSpeed = 2.4f;
        [Tooltip("回答したときに音符が跳ねる高さ(px)")]
        public float noteBounceHeight = 22f;
        [Tooltip("跳ねる時間(秒)")]
        public float noteBounceDuration = 0.4f;

        [Header("右パネル(曲の雰囲気) ※現在のシーンでは未使用")]
        [Tooltip("パネルの見出し。感情を測っていると感じさせないよう、曲の話として見せる")]
        public string moodPanelTitle = "いまの曲";
        [Tooltip("V/A/D の代わりに見せる言葉(V, A, D の順)")]
        public string[] moodLabels = { "明るさ", "速さ", "力強さ" };

        /// <summary>軸に対応する「曲の性質」の表示名を返す。</summary>
        public string GetMoodLabel(SamAxis axis)
        {
            int i = (int)axis;
            return moodLabels != null && i < moodLabels.Length ? moodLabels[i] : axis.ToString();
        }

        /// <summary>回答(軸と値1〜9)に対応する音符バーの色を返す。</summary>
        public Color GetAnswerColor(SamAxis axis, int value)
        {
            float t = (value - EmotionMath.MinAnswer) / (float)(EmotionMath.MaxAnswer - EmotionMath.MinAnswer);
            Gradient g;
            switch (axis)
            {
                case SamAxis.Valence: g = valenceAnswerGradient; break;
                case SamAxis.Arousal: g = arousalAnswerGradient; break;
                default: g = dominanceAnswerGradient; break;
            }
            return g != null ? g.Evaluate(Mathf.Clamp01(t)) : GetAxisColor(axis);
        }

        private static Gradient MakeGradient(Color low, Color mid, Color high)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(low, 0f), new GradientColorKey(mid, 0.5f), new GradientColorKey(high, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        /// <summary>軸の色を返す。</summary>
        public Color GetAxisColor(SamAxis axis)
        {
            switch (axis)
            {
                case SamAxis.Valence: return valenceColor;
                case SamAxis.Arousal: return arousalColor;
                default: return dominanceColor;
            }
        }
    }
}
