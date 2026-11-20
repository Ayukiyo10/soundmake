using System.Collections.Generic;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 質問の前にキャラクターが話す台詞。台詞を0行にすると説明を飛ばして質問から始まる。
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueConfig", menuName = "EmotionComposer/Dialogue Config")]
    public sealed class DialogueConfig : ScriptableObject
    {
        [Header("キャラクター")]
        [Tooltip("名前の欄に出す文字。空なら名前の欄を出さない")]
        public string speakerName = "ナビ";
        [Tooltip("キャラクターの絵。空なら仮の絵(図形)を出す")]
        public Sprite characterSprite;

        [Header("台詞(1つの要素 = 1回のクリックで送る1画面ぶん)")]
        [Tooltip("仮の台詞です。自由に書き換えてください。改行もできます")]
        [TextArea(2, 5)]
        public List<string> lines = new List<string>
        {
            "やあ、はじめまして。来てくれてありがとう。",
            "ここでは、きみの「いまの気持ち」を音楽にするよ。",
            "これから9つの質問をするね。\n絵を見て、いまの気持ちにいちばん近いところを選んでね。",
            "正解はないよ。考えこまずに、感じたままでだいじょうぶ。",
            "答えるたびに、少しずつ音が重なっていくよ。",
            "最後に、きみだけの曲ができあがる。\nそれじゃあ、はじめよう。",
        };

        [Header("表示")]
        [Tooltip("1秒に出す文字数(0 なら一度に全部出す)")]
        [Range(0f, 120f)] public float charactersPerSecond = 28f;
        [Tooltip("右上に「スキップ」ボタンを出すか")]
        public bool showSkipButton = true;
        public string skipLabel = "スキップ";

        public bool HasLines
        {
            get
            {
                if (lines == null) return false;
                foreach (var l in lines) if (!string.IsNullOrWhiteSpace(l)) return true;
                return false;
            }
        }
    }
}
