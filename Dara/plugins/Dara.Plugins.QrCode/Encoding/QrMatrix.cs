using Dara.Plugins.QrCode.Values;

namespace Dara.Plugins.QrCode.Encoding;

// the modules of one QR code: finder, alignment and timing patterns, format and version information, the codewords in
// the zigzag order of the standard and the one of the eight masks with the lowest penalty
internal sealed class QrMatrix
{
    private static readonly bool[] FinderLike = [true, false, true, true, true, false, true, false, false, false, false];

    private readonly bool[,] _dark;
    private readonly bool[,] _function;

    private QrMatrix(int version)
    {
        Size = 17 + 4 * version;
        _dark = new bool[Size, Size];
        _function = new bool[Size, Size];
    }

    public int Size { get; }

    public bool IsDark(int x, int y)
    {
        return _dark[y, x];
    }

    public static QrMatrix Create(int version, ErrorCorrection level, byte[] codewords)
    {
        var matrix = new QrMatrix(version);
        matrix.DrawFunctionPatterns(version, level);
        matrix.DrawCodewords(codewords);

        var best = 0;
        var lowest = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            matrix.ApplyMask(mask);
            matrix.DrawFormat(level, mask);
            var penalty = matrix.Penalty();
            if (penalty < lowest)
            {
                best = mask;
                lowest = penalty;
            }

            matrix.ApplyMask(mask);
        }

        matrix.ApplyMask(best);
        matrix.DrawFormat(level, best);
        return matrix;
    }

    private void DrawFunctionPatterns(int version, ErrorCorrection level)
    {
        for (var i = 0; i < Size; i++)
        {
            SetFunction(6, i, i % 2 == 0);
            SetFunction(i, 6, i % 2 == 0);
        }

        DrawFinder(3, 3);
        DrawFinder(Size - 4, 3);
        DrawFinder(3, Size - 4);

        var positions = AlignmentPositions(version);
        var last = positions.Length - 1;
        for (var i = 0; i <= last; i++)
        {
            for (var j = 0; j <= last; j++)
            {
                var onFinder = (i == 0 && j == 0) || (i == 0 && j == last) || (i == last && j == 0);
                if (!onFinder)
                    DrawAlignment(positions[i], positions[j]);
            }
        }

        DrawFormat(level, 0);
        DrawVersion(version);
    }

    // rows and columns of the alignment patterns of versions 1 to 10
    private static int[] AlignmentPositions(int version)
    {
        int[][] positions = [[], [6, 18], [6, 22], [6, 26], [6, 30], [6, 34], [6, 22, 38], [6, 24, 42], [6, 26, 46], [6, 28, 50]];
        return positions[version - 1];
    }

    // the finder pattern with its light separator, cut where it meets the edge
    private void DrawFinder(int centerX, int centerY)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                var x = centerX + dx;
                var y = centerY + dy;
                var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                if (x >= 0 && x < Size && y >= 0 && y < Size)
                    SetFunction(x, y, distance != 2 && distance != 4);
            }
        }
    }

    private void DrawAlignment(int centerX, int centerY)
    {
        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
                SetFunction(centerX + dx, centerY + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }
    }

    // the level and the mask in a BCH (15, 5) code, both copies, and the dark module next to the lower copy
    private void DrawFormat(ErrorCorrection level, int mask)
    {
        var levelBits = level switch
        {
            ErrorCorrection.Low => 1,
            ErrorCorrection.Medium => 0,
            ErrorCorrection.Quartile => 3,
            _ => 2,
        };
        var data = (levelBits << 3) | mask;
        var remainder = data;
        for (var i = 0; i < 10; i++)
            remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);

        var bits = ((data << 10) | remainder) ^ 0x5412;
        for (var i = 0; i <= 5; i++)
            SetFunction(8, i, Bit(bits, i));

        SetFunction(8, 7, Bit(bits, 6));
        SetFunction(8, 8, Bit(bits, 7));
        SetFunction(7, 8, Bit(bits, 8));
        for (var i = 9; i < 15; i++)
            SetFunction(14 - i, 8, Bit(bits, i));

        for (var i = 0; i < 8; i++)
            SetFunction(Size - 1 - i, 8, Bit(bits, i));

        for (var i = 8; i < 15; i++)
            SetFunction(8, Size - 15 + i, Bit(bits, i));

        SetFunction(8, Size - 8, true);
    }

    // from version 7 the version in a BCH (18, 6) code, next to the two finders it touches
    private void DrawVersion(int version)
    {
        if (version < 7)
            return;

        var remainder = version;
        for (var i = 0; i < 12; i++)
            remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);

        var bits = (version << 12) | remainder;
        for (var i = 0; i < 18; i++)
        {
            var a = Size - 11 + i % 3;
            var b = i / 3;
            SetFunction(a, b, Bit(bits, i));
            SetFunction(b, a, Bit(bits, i));
        }
    }

    // two columns at a time from the right, up and down in turn, skipping the vertical timing pattern; modules left
    // over after the last codeword stay light
    private void DrawCodewords(byte[] codewords)
    {
        var index = 0;
        for (var right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
                right = 5;

            var upward = ((right + 1) & 2) == 0;
            for (var step = 0; step < Size; step++)
            {
                var y = upward ? Size - 1 - step : step;
                for (var column = 0; column < 2; column++)
                {
                    var x = right - column;
                    if (_function[y, x] || index >= codewords.Length * 8)
                        continue;

                    _dark[y, x] = Bit(codewords[index >> 3], 7 - (index & 7));
                    index++;
                }
            }
        }
    }

    // a mask flips the data modules where its condition holds; applied twice it undoes itself
    private void ApplyMask(int mask)
    {
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var flip = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
                };
                if (flip && !_function[y, x])
                    _dark[y, x] = !_dark[y, x];
            }
        }
    }

    // the four penalty rules of the standard: long runs, 2x2 blocks, finder-like patterns and the balance of dark modules
    private int Penalty()
    {
        var penalty = 0;
        for (var i = 0; i < Size; i++)
        {
            var line = i;
            penalty += LinePenalty(k => _dark[line, k]) + LinePenalty(k => _dark[k, line]);
        }

        for (var y = 0; y < Size - 1; y++)
        {
            for (var x = 0; x < Size - 1; x++)
            {
                var color = _dark[y, x];
                if (color == _dark[y, x + 1] && color == _dark[y + 1, x] && color == _dark[y + 1, x + 1])
                    penalty += 3;
            }
        }

        var dark = 0;
        foreach (var module in _dark)
            dark += module ? 1 : 0;

        var total = Size * Size;
        penalty += ((Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1) * 10;
        return penalty;
    }

    private int LinePenalty(Func<int, bool> at)
    {
        var penalty = 0;
        var run = 1;
        for (var k = 1; k <= Size; k++)
        {
            if (k < Size && at(k) == at(k - 1))
            {
                run++;
                continue;
            }

            if (run >= 5)
                penalty += 3 + run - 5;

            run = 1;
        }

        for (var start = 0; start + FinderLike.Length <= Size; start++)
        {
            var forward = true;
            var backward = true;
            for (var k = 0; k < FinderLike.Length; k++)
            {
                forward &= at(start + k) == FinderLike[k];
                backward &= at(start + k) == FinderLike[FinderLike.Length - 1 - k];
            }

            penalty += (forward ? 40 : 0) + (backward ? 40 : 0);
        }

        return penalty;
    }

    private void SetFunction(int x, int y, bool dark)
    {
        _dark[y, x] = dark;
        _function[y, x] = true;
    }

    private static bool Bit(int value, int index)
    {
        return ((value >> index) & 1) == 1;
    }
}
