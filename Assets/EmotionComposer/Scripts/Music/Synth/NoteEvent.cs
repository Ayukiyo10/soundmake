using System.Threading;

namespace EmotionComposer.Music.Synth
{
    /// <summary>
    /// 1音ぶんの発音予約。時刻はオーディオの絶対サンプル位置
    /// (= AudioSettings.dspTime × サンプルレート)。
    /// </summary>
    public struct NoteEvent
    {
        /// <summary>発音するサンプル位置(絶対)</summary>
        public long startSample;
        /// <summary>鳴らす長さ(サンプル数)。この後リリースに入る</summary>
        public int durationSamples;
        /// <summary>音色番号(InstrumentBank の並び)</summary>
        public int patch;
        /// <summary>MIDIノート番号(小数で微妙なずれも表せる)</summary>
        public float midi;
        /// <summary>強さ(0〜1)</summary>
        public float velocity;
    }

    /// <summary>
    /// メインスレッド(書き込み1つ)→オーディオスレッド(読み出し1つ)の
    /// ロックフリーなリングバッファ。中身は事前確保した配列だけで、GCアロケーションは起きない。
    /// </summary>
    public sealed class NoteEventQueue
    {
        private readonly NoteEvent[] _buffer;
        private readonly int _mask;
        private long _write; // メインスレッドだけが書く
        private long _read;  // オーディオスレッドだけが書く

        /// <param name="capacityPow2">容量(2のべき乗に切り上げる)</param>
        public NoteEventQueue(int capacityPow2 = 2048)
        {
            int cap = 1;
            while (cap < capacityPow2) cap <<= 1;
            _buffer = new NoteEvent[cap];
            _mask = cap - 1;
        }

        /// <summary>メインスレッドから追加。いっぱいなら false。</summary>
        public bool TryEnqueue(in NoteEvent e)
        {
            long w = _write;
            long r = Volatile.Read(ref _read);
            if (w - r >= _buffer.Length) return false;
            _buffer[w & _mask] = e;
            Volatile.Write(ref _write, w + 1);
            return true;
        }

        /// <summary>オーディオスレッドから取り出し。</summary>
        public bool TryDequeue(out NoteEvent e)
        {
            long r = _read;
            long w = Volatile.Read(ref _write);
            if (r >= w) { e = default; return false; }
            e = _buffer[r & _mask];
            Volatile.Write(ref _read, r + 1);
            return true;
        }

        /// <summary>メインスレッドから:未処理をすべて捨てる(読み出し側に追いつかせる)</summary>
        public int PendingCount => (int)(Volatile.Read(ref _write) - Volatile.Read(ref _read));
    }
}
