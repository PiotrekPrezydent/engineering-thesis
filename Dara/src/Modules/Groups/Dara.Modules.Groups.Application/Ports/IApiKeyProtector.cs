using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.Ports;

// the plain key exists only in the command that adds it and right before a call of the model
public interface IApiKeyProtector
{
    EncryptedApiKey Protect(string apiKey);

    string Unprotect(EncryptedApiKey key);
}
