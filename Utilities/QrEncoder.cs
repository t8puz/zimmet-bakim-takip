using System;
using System.Collections.Generic;
using System.Text;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// Ek paket gerektirmeyen QR kod üreticisi (ISO/IEC 18004).
    /// Bayt kipi (UTF-8), hata düzeltme seviyesi M (~%15), sürüm 1–10 (en fazla 213 bayt).
    /// Cihaz etiketleri için yeterli; daha uzun metin <see cref="ArgumentException"/> fırlatır.
    /// </summary>
    public static class QrEncoder
    {
        public const int MaxBytes = 213;

        // Sürüm başına (toplam kod sözcüğü, blok başına EC sözcüğü, 1. grup blok sayısı, 1. grup veri sözcüğü, 2. grup blok sayısı, 2. grup veri sözcüğü) — seviye M
        private static readonly (int Total, int Ec, int B1, int D1, int B2, int D2)[] Blocks =
        {
            default,
            (26, 10, 1, 16, 0, 0),
            (44, 16, 1, 28, 0, 0),
            (70, 26, 1, 44, 0, 0),
            (100, 18, 2, 32, 0, 0),
            (134, 24, 2, 43, 0, 0),
            (172, 16, 4, 27, 0, 0),
            (196, 18, 4, 31, 0, 0),
            (242, 22, 2, 38, 2, 39),
            (292, 22, 3, 36, 2, 37),
            (346, 26, 4, 43, 1, 44),
        };

        private static readonly int[][] AlignmentCenters =
        {
            Array.Empty<int>(), Array.Empty<int>(),
            new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 },
            new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 },
        };

        /// <summary>Metni QR matrisine çevirir: [satır, sütun], true = koyu modül. Sessiz bölge (kenar boşluğu) dahil değildir.</summary>
        public static bool[,] Encode(string text) => EncodeBytes(Encoding.UTF8.GetBytes(text));

        public static bool[,] EncodeBytes(byte[] data)
        {
            int version = ChooseVersion(data.Length);
            byte[] codewords = AddErrorCorrection(BuildDataCodewords(data, version), version);

            int size = version * 4 + 17;
            var modules = new bool[size, size];
            var isFunction = new bool[size, size];
            DrawFunctionPatterns(modules, isFunction, version);
            PlaceCodewords(modules, isFunction, codewords);

            // En düşük cezalı maskeyi seç (okunabilirlik için)
            int bestMask = 0;
            long bestPenalty = long.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                ApplyMask(modules, isFunction, mask);
                DrawFormatBits(modules, isFunction, mask);
                long penalty = Penalty(modules);
                if (penalty < bestPenalty) { bestPenalty = penalty; bestMask = mask; }
                ApplyMask(modules, isFunction, mask); // XOR geri alır
            }
            ApplyMask(modules, isFunction, bestMask);
            DrawFormatBits(modules, isFunction, bestMask);
            return modules;
        }

        private static int ChooseVersion(int byteCount)
        {
            for (int v = 1; v <= 10; v++)
            {
                int capacityBits = (Blocks[v].B1 * Blocks[v].D1 + Blocks[v].B2 * Blocks[v].D2) * 8;
                int needed = 4 + (v <= 9 ? 8 : 16) + byteCount * 8;
                if (needed <= capacityBits) return v;
            }
            throw new ArgumentException($"QR kod için metin çok uzun ({byteCount} bayt, en fazla {MaxBytes}).");
        }

        internal static byte[] BuildDataCodewords(byte[] data, int version)
        {
            var b = Blocks[version];
            int dataCount = b.B1 * b.D1 + b.B2 * b.D2;
            var bits = new List<bool>(dataCount * 8);
            void Append(int value, int length)
            {
                for (int i = length - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
            }

            Append(0b0100, 4);                              // bayt kipi
            Append(data.Length, version <= 9 ? 8 : 16);     // karakter sayısı
            foreach (byte x in data) Append(x, 8);

            int capacity = dataCount * 8;
            Append(0, Math.Min(4, capacity - bits.Count));  // sonlandırıcı
            Append(0, (8 - bits.Count % 8) % 8);            // bayta tamamla

            var result = new byte[dataCount];
            for (int i = 0; i < bits.Count; i++)
                if (bits[i]) result[i >> 3] |= (byte)(0x80 >> (i & 7));
            for (int i = bits.Count / 8, pad = 0; i < dataCount; i++, pad ^= 1)
                result[i] = pad == 0 ? (byte)0xEC : (byte)0x11; // dolgu baytları
            return result;
        }

        internal static byte[] AddErrorCorrection(byte[] data, int version)
        {
            var b = Blocks[version];
            var dataBlocks = new List<byte[]>();
            var ecBlocks = new List<byte[]>();
            byte[] generator = GeneratorPolynomial(b.Ec);

            int offset = 0;
            for (int i = 0; i < b.B1 + b.B2; i++)
            {
                int len = i < b.B1 ? b.D1 : b.D2;
                var block = new byte[len];
                Array.Copy(data, offset, block, 0, len);
                offset += len;
                dataBlocks.Add(block);
                ecBlocks.Add(ReedSolomonRemainder(block, generator));
            }

            // Bloklar sütun sütun iç içe geçirilir: önce veri, sonra hata düzeltme sözcükleri
            var result = new List<byte>(b.Total);
            int maxData = Math.Max(b.D1, b.D2);
            for (int i = 0; i < maxData; i++)
                foreach (var block in dataBlocks)
                    if (i < block.Length) result.Add(block[i]);
            for (int i = 0; i < b.Ec; i++)
                foreach (var block in ecBlocks)
                    result.Add(block[i]);
            return result.ToArray();
        }

        // ---- GF(256), ilkel polinom x^8 + x^4 + x^3 + x^2 + 1 ----

        private static byte Multiply(byte x, byte y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        /// <summary>Kökleri α^0 … α^(degree-1) olan üreteç polinomu (baş katsayı 1 hariç, yüksek dereceden düşüğe).</summary>
        private static byte[] GeneratorPolynomial(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            byte root = 1;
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

        internal static byte[] ReedSolomonRemainder(byte[] data, byte[] generator)
        {
            var result = new byte[generator.Length];
            foreach (byte value in data)
            {
                byte factor = (byte)(value ^ result[0]);
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[^1] = 0;
                for (int i = 0; i < result.Length; i++)
                    result[i] ^= Multiply(generator[i], factor);
            }
            return result;
        }

        // ---- Sabit desenler ----

        private static void DrawFunctionPatterns(bool[,] m, bool[,] f, int version)
        {
            int size = m.GetLength(0);

            for (int i = 0; i < size; i++)
            {
                Set(m, f, 6, i, i % 2 == 0); // zamanlama deseni (satır 6)
                Set(m, f, i, 6, i % 2 == 0); // zamanlama deseni (sütun 6)
            }

            DrawFinder(m, f, 3, 3);
            DrawFinder(m, f, 3, size - 4);
            DrawFinder(m, f, size - 4, 3);

            int[] centers = AlignmentCenters[version];
            int n = centers.Length;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    bool overlapsFinder = (i == 0 && j == 0) || (i == 0 && j == n - 1) || (i == n - 1 && j == 0);
                    if (overlapsFinder) continue;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            Set(m, f, centers[i] + dy, centers[j] + dx, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }

            // Biçim bilgisi alanlarını ayır (gerçek bitler maske seçilince yazılır)
            DrawFormatBits(m, f, 0);

            if (version >= 7)
            {
                int rem = version;
                for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
                int bits = (version << 12) | rem;
                for (int i = 0; i < 18; i++)
                {
                    bool bit = ((bits >> i) & 1) != 0;
                    int a = size - 11 + i % 3, b = i / 3;
                    Set(m, f, b, a, bit); // sağ üst blok
                    Set(m, f, a, b, bit); // sol alt blok
                }
            }
        }

        private static void DrawFinder(bool[,] m, bool[,] f, int row, int col)
        {
            int size = m.GetLength(0);
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int r = row + dy, c = col + dx;
                    if (r < 0 || r >= size || c < 0 || c >= size) continue;
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    Set(m, f, r, c, dist != 2 && dist != 4); // dist 4 = ayırıcı (açık)
                }
        }

        internal static int FormatBits(int mask)
        {
            int data = (0 << 3) | mask; // seviye M = 00
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            return ((data << 10) | rem) ^ 0x5412;
        }

        private static void DrawFormatBits(bool[,] m, bool[,] f, int mask)
        {
            int size = m.GetLength(0);
            int bits = FormatBits(mask);
            bool Bit(int i) => ((bits >> i) & 1) != 0;

            // Sol üst çevresindeki kopya
            for (int i = 0; i <= 5; i++) Set(m, f, i, 8, Bit(i));
            Set(m, f, 7, 8, Bit(6));
            Set(m, f, 8, 8, Bit(7));
            Set(m, f, 8, 7, Bit(8));
            for (int i = 9; i < 15; i++) Set(m, f, 8, 14 - i, Bit(i));

            // Sağ üst ve sol alttaki ikinci kopya
            for (int i = 0; i < 8; i++) Set(m, f, 8, size - 1 - i, Bit(i));
            for (int i = 8; i < 15; i++) Set(m, f, size - 15 + i, 8, Bit(i));
            Set(m, f, size - 8, 8, true); // her zaman koyu modül
        }

        private static void Set(bool[,] m, bool[,] f, int row, int col, bool dark)
        {
            m[row, col] = dark;
            f[row, col] = true;
        }

        // ---- Veri yerleşimi ve maske ----

        private static void PlaceCodewords(bool[,] m, bool[,] f, byte[] codewords)
        {
            int size = m.GetLength(0);
            int bitIndex = 0, totalBits = codewords.Length * 8;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5; // dikey zamanlama sütunu atlanır
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int col = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int row = upward ? size - 1 - vert : vert;
                        if (f[row, col] || bitIndex >= totalBits) continue;
                        m[row, col] = ((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                        bitIndex++;
                    }
            }
        }

        internal static bool MaskBit(int mask, int row, int col) => mask switch
        {
            0 => (row + col) % 2 == 0,
            1 => row % 2 == 0,
            2 => col % 3 == 0,
            3 => (row + col) % 3 == 0,
            4 => (row / 2 + col / 3) % 2 == 0,
            5 => row * col % 2 + row * col % 3 == 0,
            6 => (row * col % 2 + row * col % 3) % 2 == 0,
            _ => ((row + col) % 2 + row * col % 3) % 2 == 0
        };

        private static void ApplyMask(bool[,] m, bool[,] f, int mask)
        {
            int size = m.GetLength(0);
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (!f[r, c] && MaskBit(mask, r, c)) m[r, c] = !m[r, c];
        }

        // ---- Maske cezası (standarttaki 4 kural) ----

        private static long Penalty(bool[,] m)
        {
            int size = m.GetLength(0);
            long penalty = 0;

            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < size; a++)
                {
                    int run = 1;
                    for (int b = 1; b <= size; b++)
                    {
                        bool same = b < size && Get(m, pass, a, b) == Get(m, pass, a, b - 1);
                        if (same) { run++; continue; }
                        if (run >= 5) penalty += 3 + (run - 5);
                        run = 1;
                    }
                    // 1:1:3:1:1 bulucu benzeri desen, bir yanında 4 açık modülle
                    for (int b = 0; b + 11 <= size; b++)
                    {
                        if (Matches(m, pass, a, b, "10111010000") || Matches(m, pass, a, b, "00001011101"))
                            penalty += 40;
                    }
                }

            for (int r = 0; r < size - 1; r++)
                for (int c = 0; c < size - 1; c++)
                {
                    bool v = m[r, c];
                    if (v == m[r, c + 1] && v == m[r + 1, c] && v == m[r + 1, c + 1]) penalty += 3;
                }

            int dark = 0;
            foreach (bool v in m) if (v) dark++;
            int total = size * size;
            // Koyu oranının %50'den her %5'lik sapması 10 puan
            int steps = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            penalty += Math.Max(0, steps) * 10;
            return penalty;
        }

        private static bool Get(bool[,] m, int pass, int a, int b) => pass == 0 ? m[a, b] : m[b, a];

        private static bool Matches(bool[,] m, int pass, int a, int start, string pattern)
        {
            for (int i = 0; i < pattern.Length; i++)
                if (Get(m, pass, a, start + i) != (pattern[i] == '1')) return false;
            return true;
        }
    }
}
