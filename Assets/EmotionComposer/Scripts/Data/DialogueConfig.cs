using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 質問の前にキャラクターが話す台詞と、キャラクターの絵(表情)。
    /// 台詞を0行にすると説明を飛ばして質問から始まる。
    /// 絵は Assets/EmotionComposer/Art/Navi に「表情名.png」「表情名_blink.png」「表情名_talk.png」
    /// 「表情名_talkblink.png」の名前で置くと、自動で「表情」に登録される。
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueConfig", menuName = "EmotionComposer/Dialogue Config")]
    public sealed class DialogueConfig : ScriptableObject
    {
        /// <summary>台詞ごとに付けられる動き。</summary>
        public enum Motion
        {
            [InspectorName("なし")] None = 0,
            [InspectorName("ジャンプ")] Jump = 1,
            [InspectorName("うなずく")] Nod = 2,
            [InspectorName("ぷるぷる")] Shake = 3,
            [InspectorName("ぽよん")] Pop = 4,
            [InspectorName("かたむく")] Tilt = 5,
        }

        [Serializable]
        public sealed class Expression
        {
            [Tooltip("表情の名前(台詞の「表情」で選ぶときの名前)")]
            public string name = "通常";
            [Tooltip("ふだんの絵(目を開けて口を閉じた絵)")]
            public Sprite sprite;
            [Tooltip("まばたき用:目を閉じた絵。空ならまばたきしない")]
            public Sprite blink;
            [Tooltip("口パク用:口を開けた絵。空なら口パクしない")]
            public Sprite talk;
            [Tooltip("口を開けたまま目を閉じた絵(なくてもよい)")]
            public Sprite talkBlink;
        }

        [Serializable]
        public sealed class Line
        {
            [TextArea(2, 5)] public string text = "";
            [Tooltip("この台詞の表情。空なら「表情」のいちばん上")]
            public string expression = "";
            [Tooltip("この台詞を出すときの動き")]
            public Motion motion = Motion.None;

            public Line() { }
            public Line(string text, string expression = "", Motion motion = Motion.None)
            {
                this.text = text;
                this.expression = expression;
                this.motion = motion;
            }
        }

        [Header("キャラクター")]
        [Tooltip("名前の欄に出す文字。空なら名前の欄を出さない")]
        public string speakerName = "ナビ";
        [Tooltip("表情の一覧。いちばん上が基本の表情。絵が1枚もなければ仮の絵(図形)を出す")]
        public List<Expression> expressions = new List<Expression> { new Expression() };
        [Tooltip("キャラクターの絵の大きさ(1 = 520x560)。大きくすると下側は台詞の枠の後ろに隠れる")]
        [Range(0.5f, 2.5f)] public float characterScale = 1.5f;
        [Tooltip("キャラクターの位置のずれ(px、1920x1080 基準。X は右、Y は上がプラス)")]
        public Vector2 characterOffset = new Vector2(0f, 140f);

        [Header("台詞(1つの要素 = 1回のクリックで送る1画面ぶん)")]
        public List<Line> script = DefaultScript();

        [Header("表示")]
        [Tooltip("1秒に出す文字数(0 なら一度に全部出す)")]
        [Range(0f, 120f)] public float charactersPerSecond = 28f;
        [Tooltip("右上に「スキップ」ボタンを出すか")]
        public bool showSkipButton = true;
        public string skipLabel = "スキップ";

        [Header("まばたき・口パク")]
        [Tooltip("まばたきの間隔(秒)の最小と最大")]
        public Vector2 blinkInterval = new Vector2(2.5f, 5.5f);
        [Tooltip("目を閉じている時間(秒)")]
        [Range(0.04f, 0.4f)] public float blinkDuration = 0.12f;
        [Tooltip("ときどき2回続けてまばたきする確率")]
        [Range(0f, 1f)] public float doubleBlinkChance = 0.2f;
        [Tooltip("口を開け閉めする間隔(秒)")]
        [Range(0.05f, 0.4f)] public float mouthInterval = 0.11f;

        // ---- 以前の形式(移行用。インスペクターには出さない) ----
        [SerializeField, HideInInspector] private Sprite characterSprite;
        [SerializeField, HideInInspector] private List<string> lines = new List<string>();

        private static readonly string[] DefaultTexts =
        {
            "やあ、はじめまして。来てくれてありがとう。",
            "ここでは、きみの「いまの気持ち」を音楽にするよ。",
            "これから9つの質問をするね。\n絵を見て、いまの気持ちにいちばん近いところを選んでね。",
            "正解はないよ。考えこまずに、感じたままでだいじょうぶ。",
            "答えるたびに、少しずつ音が重なっていくよ。",
            "最後に、きみだけの曲ができあがる。\nそれじゃあ、はじめよう。",
        };
        private static readonly Motion[] DefaultMotions =
            { Motion.Jump, Motion.Pop, Motion.None, Motion.Nod, Motion.Tilt, Motion.Jump };

        private static List<Line> DefaultScript()
        {
            var list = new List<Line>();
            for (int i = 0; i < DefaultTexts.Length; i++) list.Add(new Line(DefaultTexts[i], "", DefaultMotions[i]));
            return list;
        }

        public bool HasLines
        {
            get
            {
                if (script == null) return false;
                foreach (var l in script) if (l != null && !string.IsNullOrWhiteSpace(l.text)) return true;
                return false;
            }
        }

        /// <summary>名前で表情を探す。見つからない・空なら基本(いちばん上)の表情。</summary>
        public Expression FindExpression(string expressionName)
        {
            if (expressions == null || expressions.Count == 0) return null;
            if (!string.IsNullOrEmpty(expressionName))
                foreach (var e in expressions)
                    if (e != null && e.name == expressionName) return e;
            return expressions[0];
        }

        /// <summary>絵のある表情が1つでもあるか。</summary>
        public bool HasAnySprite
        {
            get
            {
                if (expressions == null) return false;
                foreach (var e in expressions) if (e != null && e.sprite != null) return true;
                return false;
            }
        }

        /// <summary>名前で表情を探し、なければ作る(自動割り当て用)。</summary>
        public Expression GetOrAddExpression(string expressionName)
        {
            if (expressions == null) expressions = new List<Expression>();
            foreach (var e in expressions)
                if (e != null && e.name == expressionName) return e;
            var added = new Expression { name = expressionName };
            expressions.Add(added);
            return added;
        }

        private void OnEnable() => Migrate();

        /// <summary>以前の形式(文字だけの台詞・絵1枚)から移す。</summary>
        private void Migrate()
        {
            bool changed = false;
            if (lines != null && lines.Count > 0)
            {
                script = new List<Line>();
                for (int i = 0; i < lines.Count; i++)
                {
                    var motion = i < DefaultTexts.Length && lines[i] == DefaultTexts[i] ? DefaultMotions[i] : Motion.None;
                    script.Add(new Line(lines[i], "", motion));
                }
                lines.Clear();
                changed = true;
            }
            if (characterSprite != null)
            {
                if (expressions == null || expressions.Count == 0) expressions = new List<Expression> { new Expression() };
                if (expressions[0].sprite == null) expressions[0].sprite = characterSprite;
                characterSprite = null;
                changed = true;
            }
            if (expressions == null || expressions.Count == 0)
            {
                expressions = new List<Expression> { new Expression() };
                changed = true;
            }
#if UNITY_EDITOR
            if (changed) UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}
