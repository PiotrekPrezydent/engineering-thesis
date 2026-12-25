namespace Dara.Modules.Plugins.Application.Files;

// what a handler needs of a file storage server, a plain copy so a handler never touches the aggregate; it has the plain
// credentials, so it lives only as long as one request
public record FileStorageServerInfo(Guid Id, string Name, string ServerTypeName, string Url, string AuthConfig)
{
    // the text of a record would show the credentials
    public override string ToString() => $"{ServerTypeName} {Name} ({Id})";
}
