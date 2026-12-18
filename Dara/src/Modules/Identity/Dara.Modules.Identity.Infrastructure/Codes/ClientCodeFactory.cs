using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Domain.Codes;
using Dara.Modules.Identity.Application.Ports;

namespace Dara.Modules.Identity.Infrastructure.Codes;

// a short code of about 40 bits; it lives 10 minutes, is used once and the endpoints that take it have a rate limit, so
// SHA-256 is enough to keep it out of the database
public class ClientCodeFactory : IClientCodeFactory
{
    public NewClientCode Create()
    {
        var code = ShortCode.New();
        return new NewClientCode(code, Hash(code));
    }

    public string Hash(string code)
    {
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(ShortCode.Normalize(code))));
    }
}
