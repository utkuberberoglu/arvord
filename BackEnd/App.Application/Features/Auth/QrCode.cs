using System.Text;

namespace App.Application.Features.Auth
{
    /// <summary>
    /// A QR code (ISO/IEC 18004) of a text, drawn as an SVG image - our own encoder, no package (user decision 2026-10-27).
    /// Only what the two-step setup needs: byte mode, error correction level M (15% of the code may be damaged), the
    /// smallest version (1-40) the text fits, the mask the standard's penalty rules prefer.
    /// </summary>
    public static class QrCode
    {
        /// <summary>The code as an SVG data link, for an &lt;img&gt; (black on white, four modules of quiet zone).</summary>
        public static string SvgDataLink(string text)
        {
            var modules = Encode(Encoding.UTF8.GetBytes(text));
            var size = modules.GetLength(0);
            const int border = 4;
            var path = new StringBuilder();
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    if (modules[y, x])
                        path.Append('M').Append(x + border).Append(',').Append(y + border).Append("h1v1h-1z");
            var full = size + border * 2;
            var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {full} {full}\" shape-rendering=\"crispEdges\">"
                + $"<rect width=\"{full}\" height=\"{full}\" fill=\"#ffffff\"/><path d=\"{path}\" fill=\"#000000\"/></svg>";
            return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        }

        // Error correction level M: codewords per block and blocks, by version (index 0 unused).
        private static readonly int[] EccPerBlock =
        [
            -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26,
            26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28
        ];
        private static readonly int[] Blocks =
        [
            -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16,
            17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49
        ];
        private const int LevelBits = 0; // M in the format information

        /// <summary>The modules, [y, x], true = dark.</summary>
        internal static bool[,] Encode(byte[] data)
        {
            var version = 1;
            while (true)
            {
                var countBits = version <= 9 ? 8 : 16;
                if (4 + countBits + data.Length * 8 <= DataCodewords(version) * 8)
                    break;
                if (++version > 40)
                    throw new ArgumentException("The text is too long for a QR code.", nameof(data));
            }
            var codewords = AddErrorCorrection(DataBits(data, version), version);
            var code = new Matrix(version);
            code.DrawFunctionPatterns();
            code.DrawCodewords(codewords);
            // The mask with the lowest penalty.
            var best = 0;
            var lowest = int.MaxValue;
            for (var mask = 0; mask < 8; mask++)
            {
                code.ApplyMask(mask);
                code.DrawFormatBits(mask);
                var penalty = code.Penalty();
                if (penalty < lowest)
                {
                    lowest = penalty;
                    best = mask;
                }
                code.ApplyMask(mask); // undoes it (XOR)
            }
            code.ApplyMask(best);
            code.DrawFormatBits(best);
            return code.Modules;
        }

        // Mode, length, the bytes, the terminator, then padding to the version's data capacity.
        private static byte[] DataBits(byte[] data, int version)
        {
            var bits = new List<bool>();
            void Append(int value, int length)
            {
                for (var i = length - 1; i >= 0; i--)
                    bits.Add(((value >> i) & 1) != 0);
            }
            Append(0b0100, 4);
            Append(data.Length, version <= 9 ? 8 : 16);
            foreach (var b in data)
                Append(b, 8);
            var capacity = DataCodewords(version) * 8;
            Append(0, Math.Min(4, capacity - bits.Count));
            Append(0, (8 - bits.Count % 8) % 8);
            for (var pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11)
                Append(pad, 8);
            var bytes = new byte[bits.Count / 8];
            for (var i = 0; i < bits.Count; i++)
                if (bits[i])
                    bytes[i >> 3] |= (byte)(1 << (7 - (i & 7)));
            return bytes;
        }

        private static int RawDataModules(int version)
        {
            var result = (16 * version + 128) * version + 64;
            if (version >= 2)
            {
                var align = version / 7 + 2;
                result -= (25 * align - 10) * align - 55;
                if (version >= 7)
                    result -= 36;
            }
            return result;
        }

        private static int DataCodewords(int version) => RawDataModules(version) / 8 - EccPerBlock[version] * Blocks[version];

        // Splits the data into blocks, adds each one's Reed-Solomon codewords, and interleaves them.
        private static byte[] AddErrorCorrection(byte[] data, int version)
        {
            var blockCount = Blocks[version];
            var eccLength = EccPerBlock[version];
            var raw = RawDataModules(version) / 8;
            var shortBlocks = blockCount - raw % blockCount;
            var shortLength = raw / blockCount;
            var divisor = Divisor(eccLength);
            var blocks = new List<byte[]>();
            for (int i = 0, k = 0; i < blockCount; i++)
            {
                var length = shortLength - eccLength + (i < shortBlocks ? 0 : 1);
                var chunk = data[k..(k + length)];
                k += length;
                var ecc = Remainder(chunk, divisor);
                var block = new List<byte>(chunk);
                if (i < shortBlocks)
                    block.Add(0); // a place holder, skipped below
                block.AddRange(ecc);
                blocks.Add(block.ToArray());
            }
            var result = new List<byte>(raw);
            for (var i = 0; i < blocks[0].Length; i++)
                for (var j = 0; j < blocks.Count; j++)
                    if (i != shortLength - eccLength || j >= shortBlocks)
                        result.Add(blocks[j][i]);
            return result.ToArray();
        }

        private static byte[] Divisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            byte root = 1;
            for (var i = 0; i < degree; i++)
            {
                for (var j = 0; j < result.Length; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < result.Length)
                        result[j] ^= result[j + 1];
                }
                root = Multiply(root, 0x02);
            }
            return result;
        }

        private static byte[] Remainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (var b in data)
            {
                var factor = (byte)(b ^ result[0]);
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[^1] = 0;
                for (var i = 0; i < result.Length; i++)
                    result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }

        // GF(2^8) with the polynomial x^8 + x^4 + x^3 + x^2 + 1.
        private static byte Multiply(byte x, byte y)
        {
            var z = 0;
            for (var i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private sealed class Matrix(int version)
        {
            private readonly int size = version * 4 + 17;
            public bool[,] Modules { get; } = new bool[version * 4 + 17, version * 4 + 17];
            private readonly bool[,] isFunction = new bool[version * 4 + 17, version * 4 + 17];

            public void DrawFunctionPatterns()
            {
                for (var i = 0; i < size; i++)
                {
                    Set(6, i, i % 2 == 0);
                    Set(i, 6, i % 2 == 0);
                }
                Finder(3, 3);
                Finder(size - 4, 3);
                Finder(3, size - 4);
                var positions = AlignmentPositions();
                var last = positions.Length - 1;
                for (var i = 0; i <= last; i++)
                    for (var j = 0; j <= last; j++)
                        if (!(i == 0 && j == 0 || i == 0 && j == last || i == last && j == 0))
                            Alignment(positions[i], positions[j]);
                DrawFormatBits(0); // reserves the area; drawn again with the chosen mask
                if (version >= 7)
                {
                    var rem = version;
                    for (var i = 0; i < 12; i++)
                        rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
                    var bits = (version << 12) | rem;
                    for (var i = 0; i < 18; i++)
                    {
                        var dark = ((bits >> i) & 1) != 0;
                        var a = size - 11 + i % 3;
                        var b = i / 3;
                        Set(a, b, dark);
                        Set(b, a, dark);
                    }
                }
            }

            public void DrawFormatBits(int mask)
            {
                var data = (LevelBits << 3) | mask;
                var rem = data;
                for (var i = 0; i < 10; i++)
                    rem = (rem << 1) ^ ((rem >> 9) * 0x537);
                var bits = ((data << 10) | rem) ^ 0x5412;
                bool Bit(int i) => ((bits >> i) & 1) != 0;
                for (var i = 0; i <= 5; i++)
                    Set(8, i, Bit(i));
                Set(8, 7, Bit(6));
                Set(8, 8, Bit(7));
                Set(7, 8, Bit(8));
                for (var i = 9; i < 15; i++)
                    Set(14 - i, 8, Bit(i));
                for (var i = 0; i < 8; i++)
                    Set(size - 1 - i, 8, Bit(i));
                for (var i = 8; i < 15; i++)
                    Set(8, size - 15 + i, Bit(i));
                Set(8, size - 8, true); // the dark module
            }

            // The zigzag: two columns at a time from the right, up and down in turn, skipping the timing column.
            public void DrawCodewords(byte[] codewords)
            {
                var i = 0;
                for (var right = size - 1; right >= 1; right -= 2)
                {
                    if (right == 6)
                        right = 5;
                    for (var vertical = 0; vertical < size; vertical++)
                        for (var j = 0; j < 2; j++)
                        {
                            var x = right - j;
                            var upward = ((right + 1) & 2) == 0;
                            var y = upward ? size - 1 - vertical : vertical;
                            if (!isFunction[y, x] && i < codewords.Length * 8)
                            {
                                Modules[y, x] = ((codewords[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                                i++;
                            }
                        }
                }
            }

            public void ApplyMask(int mask)
            {
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var invert = mask switch
                        {
                            0 => (x + y) % 2 == 0,
                            1 => y % 2 == 0,
                            2 => x % 3 == 0,
                            3 => (x + y) % 3 == 0,
                            4 => (x / 3 + y / 2) % 2 == 0,
                            5 => x * y % 2 + x * y % 3 == 0,
                            6 => (x * y % 2 + x * y % 3) % 2 == 0,
                            _ => ((x + y) % 2 + x * y % 3) % 2 == 0
                        };
                        if (invert && !isFunction[y, x])
                            Modules[y, x] = !Modules[y, x];
                    }
            }

            // The standard's four rules: long runs, 2x2 blocks, finder-like patterns, the dark share.
            public int Penalty()
            {
                var result = 0;
                for (var line = 0; line < 2; line++)
                    for (var a = 0; a < size; a++)
                    {
                        var run = 1;
                        for (var b = 1; b < size; b++)
                        {
                            if (At(line, a, b) == At(line, a, b - 1))
                            {
                                run++;
                                if (run == 5)
                                    result += 3;
                                else if (run > 5)
                                    result++;
                            }
                            else
                                run = 1;
                        }
                        for (var b = 0; b + 11 <= size; b++)
                            if (Finds(line, a, b, [true, false, true, true, true, false, true, false, false, false, false])
                                || Finds(line, a, b, [false, false, false, false, true, false, true, true, true, false, true]))
                                result += 40;
                    }
                for (var y = 0; y < size - 1; y++)
                    for (var x = 0; x < size - 1; x++)
                    {
                        var c = Modules[y, x];
                        if (c == Modules[y, x + 1] && c == Modules[y + 1, x] && c == Modules[y + 1, x + 1])
                            result += 3;
                    }
                var dark = 0;
                foreach (var module in Modules)
                    if (module)
                        dark++;
                var total = size * size;
                result += ((Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1) * 10;
                return result;
            }

            private bool At(int line, int a, int b) => line == 0 ? Modules[a, b] : Modules[b, a];

            private bool Finds(int line, int a, int b, bool[] pattern)
            {
                for (var i = 0; i < pattern.Length; i++)
                    if (At(line, a, b + i) != pattern[i])
                        return false;
                return true;
            }

            private int[] AlignmentPositions()
            {
                if (version == 1)
                    return [];
                var count = version / 7 + 2;
                var step = (version * 8 + count * 3 + 5) / (count * 4 - 4) * 2;
                var result = new int[count];
                result[0] = 6;
                for (int i = count - 1, position = size - 7; i >= 1; i--, position -= step)
                    result[i] = position;
                return result;
            }

            private void Finder(int x, int y)
            {
                for (var dy = -4; dy <= 4; dy++)
                    for (var dx = -4; dx <= 4; dx++)
                    {
                        var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && xx < size && yy >= 0 && yy < size)
                            Set(xx, yy, distance != 2 && distance != 4);
                    }
            }

            private void Alignment(int x, int y)
            {
                for (var dy = -2; dy <= 2; dy++)
                    for (var dx = -2; dx <= 2; dx++)
                        Set(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }

            private void Set(int x, int y, bool dark)
            {
                Modules[y, x] = dark;
                isFunction[y, x] = true;
            }
        }
    }
}
