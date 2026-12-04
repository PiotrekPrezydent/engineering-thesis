using System.Diagnostics.CodeAnalysis;
using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

namespace Dara.Modules.Plugins.Domain.FileStorageServers;

// a place where the files of releases physically lie, the type name picks the handler that talks to it
public class FileStorageServer : Entity, IAggregateRoot
{
    public FileStorageServerId Id { get; private set; }

    public string Name { get; private set; }

    // "dara-storage" for Dara.Storage.Api, other types are other handlers
    public string TypeName { get; private set; }

    // the root of the server, for dara-storage with its bucket (http://localhost:5290/dara-plugins)
    public string Url { get; private set; }

    // a json object only the handler of the type reads, for example the api key
    public string AuthConfig { get; private set; }

    // new collections store their releases here
    public bool IsDefault { get; private set; }

    // the account that owns the server (ADR-0035, point 16); none for the default server of the system, which only the
    // server administrator and relations granted through the api manage
    public UserId? OwnerId { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private FileStorageServer() { }
#pragma warning restore CS8618

    private FileStorageServer(FileStorageServerId id, string name, string typeName, string url, string? authConfig, bool isDefault, UserId? ownerId)
    {
        CheckRule(new StorageServerNameMustBeProvidedRule(name));
        CheckRule(new StorageServerTypeMustBeProvidedRule(typeName));

        Id = id;
        Name = name.Trim();
        TypeName = typeName.Trim();
        IsDefault = isDefault;
        OwnerId = ownerId;
        SetConnection(url, authConfig);

        AddDomainEvent(new StorageServerCreatedDomainEvent(Id, OwnerId));
    }

    // a fixed id lets the migration fill the rows of older collections and releases
    public static FileStorageServer Create(string name, string typeName, string url, string? authConfig, bool isDefault,
        FileStorageServerId? id = null, UserId? ownerId = null)
    {
        return new FileStorageServer(id ?? new FileStorageServerId(Guid.NewGuid()), name, typeName, url, authConfig, isDefault, ownerId);
    }

    // the files stay where they are, so only the address and the credentials of the same server change
    public void ChangeConnection(string url, string? authConfig)
    {
        SetConnection(url, authConfig);
    }

    [MemberNotNull(nameof(Url), nameof(AuthConfig))]
    private void SetConnection(string url, string? authConfig)
    {
        CheckRule(new StorageServerUrlMustBeAbsoluteRule(url));
        CheckRule(new StorageServerAuthConfigMustBeJsonObjectRule(authConfig));

        Url = url.Trim().TrimEnd('/');
        AuthConfig = string.IsNullOrWhiteSpace(authConfig) ? "{}" : authConfig.Trim();
    }
}
