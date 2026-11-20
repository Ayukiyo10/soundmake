using System;
using EmotionComposer.Emotion;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 質問画面(SAM)で使う絵。空欄のところは、プログラムで描いた人形と丸い点を使う。
    /// Assets/EmotionComposer/Art/SAM に決まった名前で画像を置くと、自動でここに割り当てられる
    /// (例: valence_1.png ... valence_9.png。奇数=人形、偶数=間の点。dot.png=共通の点)。
    /// </summary>
    [CreateAssetMenu(fileName = "SamArt", menuName = "EmotionComposer/SAM Art")]
    public sealed class SamArtConfig : ScriptableObject
    {
        public const int PictureCount = 5;
        public const int DotCount = 4;

        [Serializable]
        public sealed class AxisArt
        {
            [Tooltip("人形の絵(推奨 540x600 の透明PNG)。左から 回答1・3・5・7・9 の順。空欄はプログラムで描いた人形")]
            public Sprite[] pictures = new Sprite[PictureCount];
            [Tooltip("間の点の絵(推奨 128x128 の透明PNG)。左から 回答2・4・6・8 の順。空欄は「共通の点」を使う")]
            public Sprite[] dots = new Sprite[DotCount];
        }

        [Header("快さ(Valence)")]
        public AxisArt valence = new AxisArt();
        [Header("高ぶり(Arousal)")]
        public AxisArt arousal = new AxisArt();
        [Header("主導感(Dominance)")]
        public AxisArt dominance = new AxisArt();

        [Header("共通の点")]
        [Tooltip("軸ごとの点が空欄のときに使う点の絵。これも空欄なら丸い点")]
        public Sprite sharedDot;

        [Header("表示")]
        [Tooltip("人形の絵に軸の色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintPictures;
        [Tooltip("点の絵に軸の色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintDots;
        [Tooltip("点の絵の表示サイズ(px、1920x1080 基準)。点の枠の幅は 60")]
        [Range(16f, 60f)] public float dotSize = 48f;

        [Header("点の高さ(質問の種類ごと)")]
        [Tooltip("快さの質問で、点をどれだけ上に動かすか(px、1920x1080 基準。マイナスで下)")]
        [Range(-150f, 150f)] public float dotRaiseValence = 40f;
        [Tooltip("高ぶりの質問で、点をどれだけ上に動かすか")]
        [Range(-150f, 150f)] public float dotRaiseArousal = 0f;
        [Tooltip("支配感の質問で、点をどれだけ上に動かすか")]
        [Range(-150f, 150f)] public float dotRaiseDominance = 40f;

        /// <summary>質問の種類ごとの、点を上に動かす量。</summary>
        public float GetDotRaise(SamAxis axis)
        {
            switch (axis)
            {
                case SamAxis.Valence: return dotRaiseValence;
                case SamAxis.Arousal: return dotRaiseArousal;
                default: return dotRaiseDominance;
            }
        }

        public AxisArt Get(SamAxis axis)
        {
            switch (axis)
            {
                case SamAxis.Valence: return valence;
                case SamAxis.Arousal: return arousal;
                default: return dominance;
            }
        }

        /// <summary>回答値(1,3,5,7,9)の人形の絵。なければ null。</summary>
        public Sprite GetPicture(SamAxis axis, int value)
        {
            if (value < 1 || value > 9 || value % 2 == 0) return null;
            var a = Get(axis);
            int i = (value - 1) / 2;
            return a != null && a.pictures != null && i < a.pictures.Length ? a.pictures[i] : null;
        }

        /// <summary>回答値(2,4,6,8)の点の絵。軸ごとの絵がなければ共通の点、それもなければ null。</summary>
        public Sprite GetDot(SamAxis axis, int value)
        {
            if (value < 2 || value > 8 || value % 2 != 0) return null;
            var a = Get(axis);
            int i = value / 2 - 1;
            Sprite s = a != null && a.dots != null && i < a.dots.Length ? a.dots[i] : null;
            return s != null ? s : sharedDot;
        }

        /// <summary>自動割り当て用: 回答値に対応する欄に絵を入れる。</summary>
        public void SetSprite(SamAxis axis, int value, Sprite sprite)
        {
            Fix();
            var a = Get(axis);
            if (value % 2 == 1) a.pictures[(value - 1) / 2] = sprite;
            else a.dots[value / 2 - 1] = sprite;
        }

        private void Fix()
        {
            foreach (var a in new[] { valence, arousal, dominance })
            {
                if (a == null) continue;
                if (a.pictures == null || a.pictures.Length != PictureCount) Array.Resize(ref a.pictures, PictureCount);
                if (a.dots == null || a.dots.Length != DotCount) Array.Resize(ref a.dots, DotCount);
            }
        }

        private void OnValidate()
        {
            if (valence == null) valence = new AxisArt();
            if (arousal == null) arousal = new AxisArt();
            if (dominance == null) dominance = new AxisArt();
            Fix();
        }
    }
}
