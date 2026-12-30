namespace Dara.Modules.Groups.Domain.AgentOwners;

// encrypted by the application, the domain never sees the plain key
public record EncryptedApiKey(string CipherText) : IValueObject;
