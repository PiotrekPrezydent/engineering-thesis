using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Domain.Codes;

namespace Dara.Modules.Groups.Domain.Groups;

// who knows the code can join; a group has one at a time, a new one replaces it whole; without a date it does not expire
public record JoinCode(string Value, DateTime? ExpiresAt) : IValueObject
{
    public static JoinCode New(DateTime? expiresAt = null)
    {
        return new JoinCode(ShortCode.New(), ToUtc(expiresAt));
    }

    // an expired code works like a wrong one; constant time, so the answer does not tell how much of the code was right
    public bool Matches(string provided, DateTime now)
    {
        var isSame = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(ShortCode.Normalize(provided)),
            Encoding.UTF8.GetBytes(Value));
        return isSame && (ExpiresAt is null || now < ExpiresAt);
    }

    // the column keeps no time zone, a date without one is already utc
    private static DateTime? ToUtc(DateTime? date)
    {
        return date?.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(date.Value, DateTimeKind.Utc)
            : date?.ToUniversalTime();
    }
}
