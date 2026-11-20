using System;

namespace EmotionComposer.Music
{
    /// <summary>音楽まわりの小さな計算</summary>
    public static class MusicMath
    {
        /// <summary>MIDIノート番号 → 周波数(Hz)。A4=69=440Hz</summary>
        public static double MidiToFrequency(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

        /// <summary>16分音符1つの長さ(秒)</summary>
        public static double StepSeconds(double bpm) => 60.0 / Math.Max(1.0, bpm) / 4.0;
    }

    /// <summary>
    /// 決まった種(シード)から同じ乱数列を出す乱数(xorshift64*)。
    /// System.Random と違い、実行環境に依らず結果が同じになる。
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        /// <summary>種を設定し直す(使い回してGCを減らす)</summary>
        public void Reseed(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
            NextULong(); // 似た種どうしの最初の値が似ないよう1回空回し
        }

        public ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12; x ^= x << 25; x ^= x >> 27;
            _state = x;
            return x * 2685821657736338717UL;
        }

        /// <summary>0以上1未満</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        /// <summary>min以上max未満</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextDouble() * (max - min));

        public float Range(float min, float max) => min + (float)NextDouble() * (max - min);

        public bool Chance(double p) => NextDouble() < p;
    }
}
