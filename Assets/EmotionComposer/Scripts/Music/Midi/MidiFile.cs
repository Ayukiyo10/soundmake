using System;
using System.Collections.Generic;

namespace EmotionComposer.Music.Midi
{
    /// <summary>MIDIファイルから取り出した1音</summary>
    public struct MidiNote
    {
        public int track;
        public int channel;
        /// <summary>MIDIノート番号(60=C4)</summary>
        public int pitch;
        /// <summary>強さ(1〜127)</summary>
        public int velocity;
        /// <summary>開始(ティック)</summary>
        public long startTick;
        /// <summary>終了(ティック)</summary>
        public long endTick;
    }

    /// <summary>解析結果</summary>
    public sealed class MidiSong
    {
        /// <summary>4分音符あたりのティック数</summary>
        public int ticksPerQuarter = 480;
        public readonly List<MidiNote> notes = new List<MidiNote>();
        public readonly List<string> trackNames = new List<string>();
        /// <summary>最初に見つかった拍子(分子/分母)。無ければ 4/4</summary>
        public int timeSigNumerator = 4, timeSigDenominator = 4;
        /// <summary>最初に見つかったテンポ(BPM)。無ければ 120</summary>
        public double bpm = 120.0;

        /// <summary>16分音符1つのティック数</summary>
        public double TicksPerStep => ticksPerQuarter / 4.0;
    }

    /// <summary>
    /// 標準MIDIファイル(SMF フォーマット0/1)の簡易パーサー(UnityEngine非依存)。
    /// ノートのオン/オフ、テンポ、拍子、トラック名だけを読み、ほかは読み飛ばす。
    /// </summary>
    public static class MidiFile
    {
        public static MidiSong Parse(byte[] data)
        {
            if (data == null || data.Length < 14) throw new FormatException("MIDIファイルが短すぎます。");
            int pos = 0;
            if (ReadAscii(data, ref pos, 4) != "MThd") throw new FormatException("MIDIファイルではありません(MThd が見つかりません)。");
            int headerLen = (int)ReadU32(data, ref pos);
            int format = ReadU16(data, ref pos);
            int trackCount = ReadU16(data, ref pos);
            int division = ReadU16(data, ref pos);
            pos = 8 + headerLen;
            if (format > 1) throw new FormatException($"MIDIフォーマット{format}には対応していません(0 か 1 で書き出してください)。");
            if ((division & 0x8000) != 0) throw new FormatException("SMPTE形式の時間には対応していません(拍ベースで書き出してください)。");

            var song = new MidiSong { ticksPerQuarter = division };
            bool tempoFound = false, sigFound = false;

            for (int t = 0; t < trackCount && pos + 8 <= data.Length; t++)
            {
                string id = ReadAscii(data, ref pos, 4);
                int len = (int)ReadU32(data, ref pos);
                int end = Math.Min(data.Length, pos + len);
                if (id != "MTrk") { pos = end; t--; continue; } // 知らないチャンクは飛ばす
                song.trackNames.Add("");

                long tick = 0;
                int running = 0;
                // 鳴っている音:キー=(チャンネル<<8)|ノート → 開始位置と強さ(同じ音の重なりにも対応)
                var open = new Dictionary<int, Stack<(long tick, int vel)>>();

                while (pos < end)
                {
                    tick += ReadVarLen(data, ref pos);
                    int status = data[pos];
                    if (status < 0x80)
                    {
                        status = running; // ランニングステータス
                    }
                    else
                    {
                        pos++;
                        if (status < 0xF0) running = status;
                    }

                    int type = status & 0xF0;
                    int ch = status & 0x0F;
                    if (type == 0x90 || type == 0x80)
                    {
                        int note = data[pos++];
                        int vel = data[pos++];
                        int key = (ch << 8) | note;
                        if (type == 0x90 && vel > 0)
                        {
                            if (!open.TryGetValue(key, out var st)) open[key] = st = new Stack<(long, int)>();
                            st.Push((tick, vel));
                        }
                        else if (open.TryGetValue(key, out var openStack) && openStack.Count > 0)
                        {
                            var on = openStack.Pop();
                            song.notes.Add(new MidiNote { track = t, channel = ch, pitch = note, velocity = on.vel, startTick = on.tick, endTick = tick });
                        }
                    }
                    else if (type == 0xA0 || type == 0xB0 || type == 0xE0)
                    {
                        pos += 2;
                    }
                    else if (type == 0xC0 || type == 0xD0)
                    {
                        pos += 1;
                    }
                    else if (status == 0xFF)
                    {
                        int metaType = data[pos++];
                        int metaLen = (int)ReadVarLen(data, ref pos);
                        if (metaType == 0x03 && metaLen > 0)
                            song.trackNames[song.trackNames.Count - 1] = System.Text.Encoding.UTF8.GetString(data, pos, Math.Min(metaLen, end - pos));
                        else if (metaType == 0x51 && metaLen == 3 && !tempoFound)
                        {
                            int usPerQuarter = (data[pos] << 16) | (data[pos + 1] << 8) | data[pos + 2];
                            if (usPerQuarter > 0) song.bpm = 60000000.0 / usPerQuarter;
                            tempoFound = true;
                        }
                        else if (metaType == 0x58 && metaLen >= 2 && !sigFound)
                        {
                            song.timeSigNumerator = data[pos];
                            song.timeSigDenominator = 1 << data[pos + 1];
                            sigFound = true;
                        }
                        pos += metaLen;
                        if (metaType == 0x2F) break; // トラック終わり
                    }
                    else if (status == 0xF0 || status == 0xF7)
                    {
                        int sysLen = (int)ReadVarLen(data, ref pos);
                        pos += sysLen;
                    }
                    else
                    {
                        throw new FormatException($"解釈できないデータがあります(0x{status:X2})。");
                    }
                }

                // 終わりのないまま残った音はトラックの最後で閉じる
                foreach (var kv in open)
                    foreach (var on in kv.Value)
                        song.notes.Add(new MidiNote { track = t, channel = kv.Key >> 8, pitch = kv.Key & 0xFF, velocity = on.vel, startTick = on.tick, endTick = tick });

                pos = end;
            }

            song.notes.Sort((a, b) => a.startTick != b.startTick ? a.startTick.CompareTo(b.startTick) : a.pitch.CompareTo(b.pitch));
            return song;
        }

        private static string ReadAscii(byte[] d, ref int pos, int n)
        {
            if (pos + n > d.Length) throw new FormatException("ファイルが途中で終わっています。");
            string s = System.Text.Encoding.ASCII.GetString(d, pos, n);
            pos += n;
            return s;
        }

        private static uint ReadU32(byte[] d, ref int pos)
        {
            uint v = (uint)(d[pos] << 24 | d[pos + 1] << 16 | d[pos + 2] << 8 | d[pos + 3]);
            pos += 4;
            return v;
        }

        private static int ReadU16(byte[] d, ref int pos)
        {
            int v = d[pos] << 8 | d[pos + 1];
            pos += 2;
            return v;
        }

        private static long ReadVarLen(byte[] d, ref int pos)
        {
            long v = 0;
            for (int i = 0; i < 4; i++)
            {
                byte b = d[pos++];
                v = (v << 7) | (uint)(b & 0x7F);
                if ((b & 0x80) == 0) break;
            }
            return v;
        }
    }
}
