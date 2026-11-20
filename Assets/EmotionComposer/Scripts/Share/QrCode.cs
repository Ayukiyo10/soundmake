using System;
using System.Text;

namespace EmotionComposer.Share
{
    /// <summary>QRコードの誤り訂正レベル</summary>
    public enum QrEcc
    {
        Low = 0,      // 約7%
        Medium = 1,   // 約15%
        Quartile = 2, // 約25%
        High = 3,     // 約30%
    }

    /// <summary>
    /// QRコードを作る(外部ライブラリなし)。
    /// ・バイトモード(UTF-8)のみ。URL を載せる用途を想定
    /// ・型番 1〜10(最大で約170バイト)
    /// ISO/IEC 18004 の手順どおり:データ → RS誤り訂正 → 配置 → マスク選択
    /// </summary>
    public sealed class QrCode
    {
        public const int MinVersion = 1;
        public const int MaxVersion = 10;

        /// <summary>型番(1〜10)</summary>
        public int Version { get; }
        /// <summary>1辺のモジュール数(余白なし)</summary>
        public int Size { get; }
        public QrEcc Ecc { get; }
        /// <summary>使ったマスク番号(0〜7)</summary>
        public int Mask { get; }

        private readonly bool[,] _modules;   // [y, x] true=黒
        private readonly bool[,] _isFunction;

        /// <summary>(x, y) が黒か。範囲外は白。</summary>
        public bool this[int x, int y] => x >= 0 && y >= 0 && x < Size && y < Size && _modules[y, x];

        // 型番ごとの表(添字0は未使用)。行 = 誤り訂正レベル L, M, Q, H
        private static readonly int[,] EccCodewordsPerBlock =
        {
            { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18 },
            { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 },
            { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24 },
            { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28 },
        };

        private static readonly int[,] NumErrorCorrectionBlocks =
        {
            { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4 },
            { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 },
            { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8 },
            { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8 },
        };

        // 形式情報に入れる誤り訂正レベルのビット(L=01, M=00, Q=11, H=10)
        private static readonly int[] EccFormatBits = { 1, 0, 3, 2 };

        /// <summary>
        /// 文字列からQRコードを作る。入り切らなければ例外。
        /// </summary>
        /// <param name="text">載せる文字列(UTF-8 で符号化)</param>
        /// <param name="ecc">最低限の誤り訂正レベル(同じ型番に収まるなら自動で上げる)</param>
        /// <param name="forcedMask">-1 なら自動で選ぶ。0〜7 で固定(テスト用)</param>
        /// <param name="boostEcc">同じ型番に収まる範囲で誤り訂正を上げるか</param>
        public static QrCode EncodeText(string text, QrEcc ecc = QrEcc.Medium, int forcedMask = -1, bool boostEcc = true)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            return EncodeBytes(Encoding.UTF8.GetBytes(text), ecc, forcedMask, boostEcc);
        }

        public static QrCode EncodeBytes(byte[] data, QrEcc ecc = QrEcc.Medium, int forcedMask = -1, bool boostEcc = true)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (forcedMask < -1 || forcedMask > 7) throw new ArgumentOutOfRangeException(nameof(forcedMask));

            // 収まる最小の型番を探す(バイトモード:モード4bit + 文字数8/16bit + 8bit×n)
            int version = -1;
            for (int v = MinVersion; v <= MaxVersion; v++)
            {
                if (DataBitsNeeded(data.Length, v) <= NumDataCodewords(v, ecc) * 8)
                {
                    version = v;
                    break;
                }
            }
            if (version < 0) throw new ArgumentException($"QRコードに入り切りません({data.Length}バイト)");

            if (boostEcc)
            {
                for (var e = ecc + 1; e <= QrEcc.High; e++)
                    if (DataBitsNeeded(data.Length, version) <= NumDataCodewords(version, e) * 8) ecc = e;
            }

            // ビット列を作る
            var bits = new BitBuffer();
            bits.Append(0x4, 4); // バイトモード
            bits.Append(data.Length, CharCountBits(version));
            foreach (byte b in data) bits.Append(b, 8);

            int capacityBits = NumDataCodewords(version, ecc) * 8;
            bits.Append(0, Math.Min(4, capacityBits - bits.Length)); // 終端
            bits.Append(0, (8 - bits.Length % 8) % 8);               // バイト境界まで
            for (int pad = 0xEC; bits.Length < capacityBits; pad ^= 0xEC ^ 0x11) bits.Append(pad, 8);

            var codewords = new byte[bits.Length / 8];
            for (int i = 0; i < bits.Length; i++)
                if (bits[i]) codewords[i >> 3] |= (byte)(1 << (7 - (i & 7)));

            return new QrCode(version, ecc, codewords, forcedMask);
        }

        private static int CharCountBits(int version) => version <= 9 ? 8 : 16;
        private static int DataBitsNeeded(int byteCount, int version) => 4 + CharCountBits(version) + byteCount * 8;

        private QrCode(int version, QrEcc ecc, byte[] dataCodewords, int forcedMask)
        {
            Version = version;
            Ecc = ecc;
            Size = version * 4 + 17;
            _modules = new bool[Size, Size];
            _isFunction = new bool[Size, Size];

            DrawFunctionPatterns();
            byte[] all = AddEccAndInterleave(dataCodewords);
            DrawCodewords(all);

            int mask = forcedMask;
            if (mask < 0)
            {
                int minPenalty = int.MaxValue;
                for (int m = 0; m < 8; m++)
                {
                    ApplyMask(m);
                    DrawFormatBits(m);
                    int p = PenaltyScore();
                    if (p < minPenalty)
                    {
                        mask = m;
                        minPenalty = p;
                    }
                    ApplyMask(m); // XOR なのでもう一度で元に戻る
                }
            }
            ApplyMask(mask);
            DrawFormatBits(mask);
            Mask = mask;
        }

        // ------------------------------------------------------------------
        // 機能パターン
        // ------------------------------------------------------------------

        private void SetFunction(int x, int y, bool dark)
        {
            _modules[y, x] = dark;
            _isFunction[y, x] = true;
        }

        private void DrawFunctionPatterns()
        {
            // タイミングパターン
            for (int i = 0; i < Size; i++)
            {
                SetFunction(6, i, i % 2 == 0);
                SetFunction(i, 6, i % 2 == 0);
            }

            // 位置検出パターン(3隅)
            DrawFinder(3, 3);
            DrawFinder(Size - 4, 3);
            DrawFinder(3, Size - 4);

            // 位置合わせパターン
            int[] pos = AlignmentPositions();
            int n = pos.Length;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    // 位置検出パターンと重なる3か所は描かない
                    if ((i == 0 && j == 0) || (i == 0 && j == n - 1) || (i == n - 1 && j == 0)) continue;
                    DrawAlignment(pos[i], pos[j]);
                }
            }

            // 形式情報(場所の確保だけ。中身はマスク決定後)と型番情報
            DrawFormatBits(0);
            DrawVersion();
        }

        private void DrawFinder(int cx, int cy)
        {
            for (int dy = -4; dy <= 4; dy++)
            {
                for (int dx = -4; dx <= 4; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    int x = cx + dx, y = cy + dy;
                    if (x >= 0 && x < Size && y >= 0 && y < Size)
                        SetFunction(x, y, dist != 2 && dist != 4);
                }
            }
        }

        private void DrawAlignment(int cx, int cy)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    SetFunction(cx + dx, cy + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        private int[] AlignmentPositions()
        {
            if (Version == 1) return new int[0];
            int numAlign = Version / 7 + 2;
            int step = (Version * 8 + numAlign * 3 + 5) / (numAlign * 4 - 4) * 2;
            var result = new int[numAlign];
            result[0] = 6;
            for (int i = numAlign - 1, pos = Size - 7; i >= 1; i--, pos -= step) result[i] = pos;
            return result;
        }

        private void DrawFormatBits(int mask)
        {
            int data = EccFormatBits[(int)Ecc] << 3 | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = (data << 10 | rem) ^ 0x5412;

            // 左上
            for (int i = 0; i <= 5; i++) SetFunction(8, i, GetBit(bits, i));
            SetFunction(8, 7, GetBit(bits, 6));
            SetFunction(8, 8, GetBit(bits, 7));
            SetFunction(7, 8, GetBit(bits, 8));
            for (int i = 9; i < 15; i++) SetFunction(14 - i, 8, GetBit(bits, i));

            // 右上・左下
            for (int i = 0; i < 8; i++) SetFunction(Size - 1 - i, 8, GetBit(bits, i));
            for (int i = 8; i < 15; i++) SetFunction(8, Size - 15 + i, GetBit(bits, i));
            SetFunction(8, Size - 8, true); // 常に黒のモジュール
        }

        private void DrawVersion()
        {
            if (Version < 7) return;
            int rem = Version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int bits = Version << 12 | rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = GetBit(bits, i);
                int a = Size - 11 + i % 3;
                int b = i / 3;
                SetFunction(a, b, bit);
                SetFunction(b, a, bit);
            }
        }

        // ------------------------------------------------------------------
        // データ
        // ------------------------------------------------------------------

        private static int NumRawDataModules(int version)
        {
            int result = (16 * version + 128) * version + 64;
            if (version >= 2)
            {
                int numAlign = version / 7 + 2;
                result -= (25 * numAlign - 10) * numAlign - 55;
                if (version >= 7) result -= 36;
            }
            return result;
        }

        private static int NumDataCodewords(int version, QrEcc ecc) =>
            NumRawDataModules(version) / 8
            - EccCodewordsPerBlock[(int)ecc, version] * NumErrorCorrectionBlocks[(int)ecc, version];

        private byte[] AddEccAndInterleave(byte[] data)
        {
            int numBlocks = NumErrorCorrectionBlocks[(int)Ecc, Version];
            int blockEccLen = EccCodewordsPerBlock[(int)Ecc, Version];
            int rawCodewords = NumRawDataModules(Version) / 8;
            int numShortBlocks = numBlocks - rawCodewords % numBlocks;
            int shortBlockLen = rawCodewords / numBlocks;

            byte[] divisor = ReedSolomonDivisor(blockEccLen);
            var blocks = new byte[numBlocks][];
            for (int i = 0, k = 0; i < numBlocks; i++)
            {
                int datLen = shortBlockLen - blockEccLen + (i < numShortBlocks ? 0 : 1);
                var dat = new byte[datLen];
                Array.Copy(data, k, dat, 0, datLen);
                k += datLen;
                byte[] ecc = ReedSolomonRemainder(dat, divisor);

                // 短いブロックは1バイト空けて長さをそろえる(並べ替えのときに飛ばす)
                var block = new byte[shortBlockLen + 1];
                Array.Copy(dat, 0, block, 0, datLen);
                Array.Copy(ecc, 0, block, shortBlockLen + 1 - blockEccLen, blockEccLen);
                blocks[i] = block;
            }

            var result = new byte[rawCodewords];
            int r = 0;
            for (int i = 0; i < shortBlockLen + 1; i++)
            {
                for (int j = 0; j < numBlocks; j++)
                {
                    if (i != shortBlockLen - blockEccLen || j >= numShortBlocks)
                        result[r++] = blocks[j][i];
                }
            }
            return result;
        }

        private void DrawCodewords(byte[] data)
        {
            int i = 0;
            int totalBits = data.Length * 8;
            for (int right = Size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5; // タイミングパターンの列は飛ばす
                for (int vert = 0; vert < Size; vert++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? Size - 1 - vert : vert;
                        if (!_isFunction[y, x] && i < totalBits)
                        {
                            _modules[y, x] = GetBit(data[i >> 3], 7 - (i & 7));
                            i++;
                        }
                    }
                }
            }
        }

        private void ApplyMask(int mask)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    bool invert;
                    switch (mask)
                    {
                        case 0: invert = (x + y) % 2 == 0; break;
                        case 1: invert = y % 2 == 0; break;
                        case 2: invert = x % 3 == 0; break;
                        case 3: invert = (x + y) % 3 == 0; break;
                        case 4: invert = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: invert = x * y % 2 + x * y % 3 == 0; break;
                        case 6: invert = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: invert = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (invert && !_isFunction[y, x]) _modules[y, x] = !_modules[y, x];
                }
            }
        }

        // ------------------------------------------------------------------
        // マスクの評価(読み取りやすさ。値が小さいほど良い)
        // ------------------------------------------------------------------

        private int PenaltyScore()
        {
            int result = 0;

            // 規則1:同じ色が5つ以上続く(横・縦)
            for (int pass = 0; pass < 2; pass++)
            {
                for (int a = 0; a < Size; a++)
                {
                    int run = 1;
                    bool prev = Get(pass, a, 0);
                    for (int b = 1; b < Size; b++)
                    {
                        bool c = Get(pass, a, b);
                        if (c == prev)
                        {
                            run++;
                        }
                        else
                        {
                            if (run >= 5) result += run - 2;
                            run = 1;
                            prev = c;
                        }
                    }
                    if (run >= 5) result += run - 2;
                }
            }

            // 規則2:2×2 の同じ色
            for (int y = 0; y < Size - 1; y++)
                for (int x = 0; x < Size - 1; x++)
                {
                    bool c = _modules[y, x];
                    if (c == _modules[y, x + 1] && c == _modules[y + 1, x] && c == _modules[y + 1, x + 1]) result += 3;
                }

            // 規則3:位置検出パターンに似た並び(1:1:3:1:1 の前後に白4つ)
            for (int pass = 0; pass < 2; pass++)
            {
                for (int a = 0; a < Size; a++)
                {
                    for (int b = 0; b + 6 < Size; b++)
                    {
                        if (!(Get(pass, a, b) && !Get(pass, a, b + 1) && Get(pass, a, b + 2) && Get(pass, a, b + 3)
                              && Get(pass, a, b + 4) && !Get(pass, a, b + 5) && Get(pass, a, b + 6))) continue;
                        bool before = true, after = true;
                        for (int k = 1; k <= 4; k++)
                        {
                            if (Get(pass, a, b - k)) before = false;
                            if (Get(pass, a, b + 6 + k)) after = false;
                        }
                        if (before) result += 40;
                        if (after) result += 40;
                    }
                }
            }

            // 規則4:黒の割合が50%から離れている
            int dark = 0;
            foreach (bool m in _modules) if (m) dark++;
            int total = Size * Size;
            int k5 = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            result += Math.Max(0, k5) * 10;
            return result;
        }

        /// <summary>pass=0:横方向(a=行, b=列) / pass=1:縦方向。範囲外は白。</summary>
        private bool Get(int pass, int a, int b)
        {
            if (b < 0 || b >= Size) return false;
            return pass == 0 ? _modules[a, b] : _modules[b, a];
        }

        // ------------------------------------------------------------------
        // Reed-Solomon(GF(256)、原始多項式 0x11D)
        // ------------------------------------------------------------------

        private static byte[] ReedSolomonDivisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 0x02);
            }
            return result;
        }

        private static byte[] ReedSolomonRemainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }

        private static byte Multiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private static bool GetBit(int x, int i) => ((x >> i) & 1) != 0;

        /// <summary>テスト用:行ごとに '#'(黒) と '.'(白) で表した文字列</summary>
        public string ToAscii()
        {
            var sb = new StringBuilder(Size * (Size + 1));
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++) sb.Append(_modules[y, x] ? '#' : '.');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private sealed class BitBuffer
        {
            private bool[] _bits = new bool[256];
            public int Length { get; private set; }

            public bool this[int i] => _bits[i];

            public void Append(int value, int count)
            {
                if (count < 0 || count > 31) throw new ArgumentOutOfRangeException(nameof(count));
                if (Length + count > _bits.Length) Array.Resize(ref _bits, Math.Max(_bits.Length * 2, Length + count));
                for (int i = count - 1; i >= 0; i--) _bits[Length++] = ((value >> i) & 1) != 0;
            }
        }
    }
}
