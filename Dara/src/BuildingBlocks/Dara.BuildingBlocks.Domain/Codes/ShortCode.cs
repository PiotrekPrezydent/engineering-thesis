using System.Security.Cryptography;

namespace Dara.BuildingBlocks.Domain.Codes;

// a code a person reads and types: 8 characters without the ones easy to mix up (0 and O, 1, I and L), about 40 bits
public static class ShortCode
{
    public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    public const int Length = 8;

    public static string New()
    {
        return RandomNumberGenerator.GetString(Alphabet, Length);
    }

    // a person may type small letters or split the code with spaces or dashes
    public static string Normalize(string code)
    {
        return new string(code.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());
    }
}
