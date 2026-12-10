using System.Security.Cryptography;
using System.Text;

namespace Dara.Modules.Groups.Domain.Groups;

// who knows the code can join; a group has one at a time, a new one replaces it whole; without a date it does not expire
public record JoinCode(string Value, DateTime? ExpiresAt) : IValueObject
{
    // without the characters easy to mix up (0 and O, 1, I and L)
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int Length = 8;

    public static JoinCode New(DateTime? expiresAt = null)
    {
        return new JoinCode(RandomNumberGenerator.GetString(Alphabet, Length), expiresAt);
    }

    // an expired code works like a wrong one; constant time, so the answer does not tell how much of the code was right
    public bool Matches(string provided, DateTime now)
    {
        var isSame = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Normalize(provided)), Encoding.UTF8.GetBytes(Value));
        return isSame && (ExpiresAt is null || now < ExpiresAt);
    }

    // a person may type small letters or split the code with spaces or dashes
    private static string Normalize(string code)
    {
        return new string(code.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());
    }
}
