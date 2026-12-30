namespace Dara.Modules.Plugins.Domain.FileStorageServers;

// encrypted by the application, the domain never keeps the plain credentials of a server
public record EncryptedAuthConfig(string CipherText) : IValueObject;
