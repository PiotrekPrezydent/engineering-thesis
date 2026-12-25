using System.Security.Cryptography;
using System.Text;

namespace Dara.Modules.Identity.Domain.Clients;

// constant time, so the answer does not tell how much of a hash was right
internal static class CodeHash
{
    public static bool AreEqual(string stored, string presented)
    {
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(presented));
    }
}
