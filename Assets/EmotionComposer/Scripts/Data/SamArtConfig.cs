using System;
using EmotionComposer.Emotion;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 質問画面(SAM)で使う絵。空欄のところは、プログラムで描いた人形と丸い点を使う。
    /// Assets/EmotionComposer/Art/SAM に決まった名前で画像を置くと、自動でここに割り当てられる
    /// (例: valence_1.png ... valence_9.png。奇数=人形、偶数=間の点。dot.png=共通の点。
    ///  select.png=選んだときの後ろの絵、select_dot.png=点用、valence_select.png=その質問だけの絵)。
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
            [Tooltip("この質問だけ使う、選んだ人形の後ろに出る絵(空なら共通の絵)")]
            public Sprite selectBackground;
            [Tooltip("この質問の後ろの絵の大きさの倍率(共通の Select Background Scale にさらに掛ける)")]
            [Range(0.3f, 2f)] public float selectBackgroundScale = 1f;
            [Tooltip("この質問の後ろの絵の位置のずれ(px。共通の Select Background Offset にさらに足す)。+X で右、+Y で上")]
            public Vector2 selectBackgroundOffset = Vector2.zero;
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

        [Header("選んだときの後ろの絵")]
        [Tooltip("人形を選んだ(マウスを乗せた)ときに後ろに出る絵。推奨 576x636 の透明PNG(枠 288x318 の2倍)。空なら角丸の四角")]
        public Sprite selectBackground;
        [Tooltip("間の点を選んだときに後ろに出る絵。推奨 96x636 の透明PNG(枠 48x318 の2倍)。空なら角丸の四角")]
        public Sprite selectBackgroundDot;
        [Tooltip("後ろの絵に軸の色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintSelectBackground;
        [Tooltip("後ろの絵の大きさ(枠に対する倍率)。1 で枠ぴったり")]
        [Range(0.5f, 2f)] public float selectBackgroundScale = 1f;
        [Tooltip("後ろの絵の位置のずれ(px)。+X で右、+Y で上")]
        public Vector2 selectBackgroundOffset = Vector2.zero;
        [Tooltip("選んだときの絵の濃さ")]
        [Range(0f, 1f)] public float selectBackgroundAlpha = 1f;
        [Tooltip("マウスを乗せただけのときの絵の濃さ(0 で出さない)")]
        [Range(0f, 1f)] public float hoverBackgroundAlpha = 0.4f;
        [Tooltip("後ろの絵も人形といっしょに弾ませる")]
        public bool selectBackgroundPops = true;

        [Header("表示")]
        [Tooltip("人形の絵の大きさの倍率(枠は 300x330)。大きくすると隣の点と重なることがある")]
        [Range(0.5f, 2f)] public float pictureScale = 1f;
        [Tooltip("人形の絵の位置のずれ(px)。+Y で上")]
        public Vector2 pictureOffset = Vector2.zero;
        [Tooltip("人形の絵に軸の色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintPictures;
        [Tooltip("点の絵に軸の色を掛ける(白一色で描いた絵のときに ON)")]
        public bool tintDots;
        [Tooltip("点の絵の大きさ(px)。点の枠の幅は 60 なので、それより大きくすると隣のイラストに重なることがある")]
        [Range(16f, 200f)] public float dotSize = 48f;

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

        /// <summary>その質問の後ろの絵の、大きさの倍率と位置のずれ(共通の設定と合わせた値)。点は共通の設定だけ</summary>
        public void GetSelectBackgroundPlace(SamAxis axis, bool isDot, out float scale, out Vector2 offset)
        {
            scale = selectBackgroundScale;
            offset = selectBackgroundOffset;
            if (isDot) return;
            var a = Get(axis);
            if (a == null) return;
            scale *= a.selectBackgroundScale;
            offset += a.selectBackgroundOffset;
        }

        /// <summary>選んだときに後ろに出る絵。人形なら軸ごとの絵→共通の絵、点なら点用の絵。なければ null。</summary>
        public Sprite GetSelectBackground(SamAxis axis, bool isDot)
        {
            if (isDot) return selectBackgroundDot;
            var a = Get(axis);
            return a != null && a.selectBackground != null ? a.selectBackground : selectBackground;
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
