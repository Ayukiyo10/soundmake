using System;

namespace EmotionComposer.Music.Composition
{
    /// <summary>
    /// 完成した曲の構成(UnityEngine非依存。リアルタイム再生とWAV書き出しで共通)。
    /// イントロ(楽器少なめ)→ 本編。本編は「進行の長さ」ごとに区切り(セクション)、
    /// ループの周回ごとに楽器の組み合わせを変えて単調にならないようにする。
    /// </summary>
    [Serializable]
    public sealed class SongFormSettings
    {
        /// <summary>イントロの小節数</summary>
        public int introBars = 4;
        /// <summary>イントロで鳴らす層の数(先頭から)</summary>
        public int introLayers = 4;
        /// <summary>周回ごとに楽器の組み合わせを変えるか</summary>
        public bool variation = true;
    }

    public static class SongForm
    {
        public const int AllLayers = (1 << SongPlan.LayerCount) - 1;

        private static int Bit(MusicLayer l) => 1 << (int)l;

        /// <summary>
        /// 本編のセクションごとの楽器の組み合わせ(この順にくり返す)。
        /// 0: 全部 / 1: メロディを休ませて対旋律を聴かせる / 2: ドラムを抜いた静かな展開 / 3: 全部(最後にフィル)
        /// </summary>
        private static readonly int[] SectionMasks =
        {
            AllLayers,
            AllLayers & ~Bit(MusicLayer.Melody),
            AllLayers & ~(Bit(MusicLayer.Drums) | Bit(MusicLayer.HiHat) | Bit(MusicLayer.Finish)),
            AllLayers,
        };

        public static int SectionCount => SectionMasks.Length;

        /// <summary>小節 bar(曲の頭から数える)で鳴らす層のビット</summary>
        public static int LayerMaskForBar(long bar, SongFormSettings form, int sectionBars)
        {
            int intro = Math.Max(0, form.introBars);
            if (bar < intro)
            {
                int n = Math.Max(1, Math.Min(SongPlan.LayerCount, form.introLayers));
                return (1 << n) - 1;
            }
            if (!form.variation) return AllLayers;
            long section = (bar - intro) / Math.Max(1, sectionBars);
            return SectionMasks[(int)(section % SectionMasks.Length)];
        }

        /// <summary>1セクションの小節数(コード進行の長さ)</summary>
        public static int SectionBars(SongPlan plan) => Math.Max(1, plan.BarsPerLoop);

        /// <summary>
        /// つなぎ目なくループさせるのに必要な本編の小節数。
        /// 進行・メロディ・リズム・ベースの長さすべての公倍数 × (変化があればセクション数)。上限 maxBars。
        /// </summary>
        public static int SeamlessLoopBars(SongPlan plan, SongFormSettings form, int maxBars = 64)
        {
            int l = SectionBars(plan);
            if (plan.melodyBars > 0) l = Lcm(l, plan.melodyBars);
            l = Lcm(l, PatternBars(plan.kick));
            l = Lcm(l, PatternBars(plan.snare));
            l = Lcm(l, PatternBars(plan.hat));
            if (plan.bassNotes != null && plan.bassNotes.Length > 0) l = Lcm(l, Math.Max(1, plan.bassBars));
            else l = Lcm(l, PatternBars(plan.bass));
            if (form.variation) l = Lcm(l, SectionBars(plan) * SectionCount);
            return Math.Min(Math.Max(1, l), maxBars);
        }

        private static int PatternBars(string p) =>
            string.IsNullOrEmpty(p) ? 1 : Math.Max(1, (p.Length + SongPlan.StepsPerBar - 1) / SongPlan.StepsPerBar);

        private static int Gcd(int a, int b)
        {
            while (b != 0) { int t = a % b; a = b; b = t; }
            return Math.Max(1, a);
        }

        private static int Lcm(int a, int b) => a / Gcd(a, b) * b;

        /// <summary>層のビットを各層の音量の配列に変換する</summary>
        public static void MaskToGains(int mask, float[] gains, Func<int, float> volume)
        {
            for (int i = 0; i < gains.Length; i++) gains[i] = (mask & (1 << i)) != 0 ? volume(i) : 0f;
        }
    }
}
