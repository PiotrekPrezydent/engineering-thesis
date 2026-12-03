namespace Dara.Modules.Plugins.Application.Files;

// what a handler needs of a file storage server, a plain copy so a handler never touches the aggregate
public record FileStorageServerInfo(Guid Id, string Name, string TypeName, string Url, string AuthConfig);
