using Dara.Plugins.QrCode.Values;

namespace Dara.Plugins.QrCode.Encoding;

// byte mode QR codes of versions 1 to 10: the smallest version that holds the bytes at the asked level of error
// correction, or at a lower level when even version 10 does not; data and correction blocks after the tables of the
// standard, interleaved
internal static class QrEncoder
{
    public const int MaxVersion = 10;

    // per version and level (Low, Medium, Quartile, High): correction bytes per block, blocks of group 1, data bytes in a
    // block of group 1, blocks of group 2 (one data byte more each)
    private static readonly (int Correction, int Blocks1, int Data1, int Blocks2)[][] Blocks =
    [
        [(7, 1, 19, 0), (10, 1, 16, 0), (13, 1, 13, 0), (17, 1, 9, 0)],
        [(10, 1, 34, 0), (16, 1, 28, 0), (22, 1, 22, 0), (28, 1, 16, 0)],
        [(15, 1, 55, 0), (26, 1, 44, 0), (18, 2, 17, 0), (22, 2, 13, 0)],
        [(20, 1, 80, 0), (18, 2, 32, 0), (26, 2, 24, 0), (16, 4, 9, 0)],
        [(26, 1, 108, 0), (24, 2, 43, 0), (18, 2, 15, 2), (22, 2, 11, 2)],
        [(18, 2, 68, 0), (16, 4, 27, 0), (24, 4, 19, 0), (28, 4, 15, 0)],
        [(20, 2, 78, 0), (18, 4, 31, 0), (18, 2, 14, 4), (26, 4, 13, 1)],
        [(24, 2, 97, 0), (22, 2, 38, 2), (22, 4, 18, 2), (26, 4, 14, 2)],
        [(30, 2, 116, 0), (22, 3, 36, 2), (20, 4, 16, 4), (24, 4, 12, 4)],
        [(18, 2, 68, 2), (26, 4, 43, 1), (24, 6, 19, 2), (28, 6, 15, 2)],
    ];

    public static int MaxBytes => Capacity(MaxVersion, ErrorCorrection.Low);

    public static EncodedQr Encode(byte[] data, ErrorCorrection preferred)
    {
        for (var level = preferred; level >= ErrorCorrection.Low; level--)
        {
            for (var version = 1; version <= MaxVersion; version++)
            {
                if (data.Length <= Capacity(version, level))
                    return new EncodedQr(QrMatrix.Create(version, level, Codewords(data, version, level)), version, level);
            }
        }

        throw new ArgumentException($"the text is {data.Length} bytes in UTF-8, a QR code here holds at most {MaxBytes}");
    }

    private static int Capacity(int version, ErrorCorrection level)
    {
        return (DataBytes(version, level) * 8 - 4 - CountBits(version)) / 8;
    }

    private static int DataBytes(int version, ErrorCorrection level)
    {
        var (_, blocks1, data1, blocks2) = Blocks[version - 1][(int)level];
        return blocks1 * data1 + blocks2 * (data1 + 1);
    }

    private static int CountBits(int version)
    {
        return version <= 9 ? 8 : 16;
    }

    // mode, length, data, terminator and pad bytes, cut into blocks with their correction bytes and interleaved
    private static byte[] Codewords(byte[] data, int version, ErrorCorrection level)
    {
        var capacity = DataBytes(version, level);
        var bits = new List<bool>(capacity * 8);
        Append(bits, 0b0100, 4);
        Append(bits, data.Length, CountBits(version));
        foreach (var value in data)
            Append(bits, value, 8);

        Append(bits, 0, Math.Min(4, capacity * 8 - bits.Count));
        Append(bits, 0, (8 - bits.Count % 8) % 8);

        var bytes = new List<byte>(capacity);
        for (var i = 0; i < bits.Count; i += 8)
            bytes.Add((byte)Enumerable.Range(0, 8).Aggregate(0, (value, bit) => (value << 1) | (bits[i + bit] ? 1 : 0)));

        for (var pad = 0xEC; bytes.Count < capacity; pad ^= 0xEC ^ 0x11)
            bytes.Add((byte)pad);

        var (correction, blocks1, data1, blocks2) = Blocks[version - 1][(int)level];
        var dataBlocks = new List<byte[]>();
        var correctionBlocks = new List<byte[]>();
        var offset = 0;
        for (var block = 0; block < blocks1 + blocks2; block++)
        {
            var length = data1 + (block < blocks1 ? 0 : 1);
            var part = bytes.GetRange(offset, length).ToArray();
            offset += length;
            dataBlocks.Add(part);
            correctionBlocks.Add(ReedSolomon.Remainder(part, correction));
        }

        var result = new List<byte>(capacity + correction * (blocks1 + blocks2));
        for (var i = 0; i <= data1; i++)
            result.AddRange(dataBlocks.Where(part => i < part.Length).Select(part => part[i]));

        for (var i = 0; i < correction; i++)
            result.AddRange(correctionBlocks.Select(part => part[i]));

        return result.ToArray();
    }

    private static void Append(List<bool> bits, int value, int count)
    {
        for (var bit = count - 1; bit >= 0; bit--)
            bits.Add(((value >> bit) & 1) == 1);
    }
}

// a drawn code with the version and the level of error correction it got
internal sealed record EncodedQr(QrMatrix Matrix, int Version, ErrorCorrection Level);
