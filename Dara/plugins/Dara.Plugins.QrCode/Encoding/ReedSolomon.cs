namespace Dara.Plugins.QrCode.Encoding;

// the error correction bytes of one block: the remainder of the data divided by the generator polynomial, in GF(256)
// with the polynomial x^8 + x^4 + x^3 + x^2 + 1 of QR codes
internal static class ReedSolomon
{
    public static byte[] Remainder(ReadOnlySpan<byte> data, int degree)
    {
        var divisor = Divisor(degree);
        var result = new byte[degree];
        foreach (var value in data)
        {
            var factor = (byte)(value ^ result[0]);
            Array.Copy(result, 1, result, 0, degree - 1);
            result[degree - 1] = 0;
            for (var i = 0; i < degree; i++)
                result[i] ^= Multiply(divisor[i], factor);
        }

        return result;
    }

    // the generator (x - a^0)(x - a^1)...(x - a^(degree-1)) without its leading 1, highest power first
    private static byte[] Divisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        byte root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = Multiply(result[j], root);
                if (j + 1 < degree)
                    result[j] ^= result[j + 1];
            }

            root = Multiply(root, 0x02);
        }

        return result;
    }

    private static byte Multiply(byte x, byte y)
    {
        var product = 0;
        for (var bit = 7; bit >= 0; bit--)
        {
            product = (product << 1) ^ ((product >> 7) * 0x11D);
            product ^= ((y >> bit) & 1) * x;
        }

        return (byte)product;
    }
}
