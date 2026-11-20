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

    /// <summary>
    /// 画面の部品に使う絵(背景・ボタン・評価の星)。空欄はプログラムで描いた形を使う。
    /// Assets/EmotionComposer/Art/UI に決まった名前で画像を置くと自動で割り当てられる
    /// (bg_title.png、btn_start.png、star_on.png など)。
    /// </summary>
    [CreateAssetMenu(fileName = "UiArt", menuName = "EmotionComposer/UI Art")]
    public sealed class UiArtConfig : ScriptableObject
    {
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

        [Header("評価の星")]
        [Tooltip("ついている星(推奨 160x160 の透明PNG)。空ならプログラムで描いた星")]
        public Sprite starOn;
        [Tooltip("ついていない星(推奨 160x160 の透明PNG)。空なら「ついている星」を薄くして使う")]
        public Sprite starOff;
        [Tooltip("星の表示サイズ(px、1920x1080 基準)")]
        [Range(40f, 110f)] public float starSize = 80f;
        [Tooltip("ついている星にアクセント色を掛ける(白一色で描いた星のときに ON)")]
        public bool tintStars;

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
