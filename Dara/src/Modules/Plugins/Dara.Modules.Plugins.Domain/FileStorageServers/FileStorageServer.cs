using System.Diagnostics.CodeAnalysis;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;

namespace Dara.Modules.Plugins.Domain.FileStorageServers;

// a place where the files of releases physically lie, the type name picks the handler that talks to it
public class FileStorageServer : Entity, IAggregateRoot
{
    // the plain credentials of a server that needs none
    public const string EmptyAuthConfig = "{}";

    public FileStorageServerId Id { get; private set; }

    // the default server belongs to the server administrator
    public UserId OwnerId { get; private set; }

    public string Name { get; private set; }

    // "dara-storage" for Dara.Storage.Api, other types are other handlers
    public string ServerTypeName { get; private set; }

    // the root of the server, for dara-storage with its bucket (http://localhost:5290/dara-plugins)
    public string Url { get; private set; }

    // a json object only the handler of the type reads, for example the api key; null without credentials
    public EncryptedAuthConfig? EncryptedAuthConfig { get; private set; }

    public bool HasAuthConfig => EncryptedAuthConfig is not null;

    // plugins added without a server go here
    public bool IsDefault { get; private set; }

    // soft delete, removed plugins still point at the server
    public bool IsRemoved { get; private set; }

    // the last time the server was asked for its own plugin files, null before the first scan
    public DateTime? LastScannedAt { get; private set; }

    // null before the first plugin and always for the default server
    public DateTime? LastPluginAddedAt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private FileStorageServer() { }
#pragma warning restore CS8618

    private FileStorageServer(FileStorageServerId id, UserId ownerId, string name, string serverTypeName, string url,
        EncryptedAuthConfig? authConfig, bool isDefault)
    {
        CheckRule(new StorageServerTypeMustBeProvidedRule(serverTypeName));

        Id = id;
        OwnerId = ownerId;
        ServerTypeName = serverTypeName.Trim();
        IsDefault = isDefault;
        SetName(name);
        SetConnection(url, authConfig);

        AddDomainEvent(new StorageServerRegisteredDomainEvent(Id, OwnerId));
    }

    // the caller gives the id, because the encrypted credentials are bound to it
    public static FileStorageServer Register(FileStorageServerId id, UserId ownerId, string name, string serverTypeName, string url,
        EncryptedAuthConfig? authConfig)
    {
        return new FileStorageServer(id, ownerId, name, serverTypeName, url, authConfig, isDefault: false);
    }

    // only the seed, one per database
    public static FileStorageServer CreateDefault(FileStorageServerId id, UserId ownerId, string name, string serverTypeName, string url,
        EncryptedAuthConfig? authConfig)
    {
        return new FileStorageServer(id, ownerId, name, serverTypeName, url, authConfig, isDefault: true);
    }

    // the plain credentials as they are encrypted; null when there are none
    public static string? ReadAuthConfig(string? authConfig)
    {
        var rule = new StorageServerAuthConfigMustBeJsonObjectRule(authConfig);
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);

        return string.IsNullOrWhiteSpace(authConfig) || authConfig.Trim() == EmptyAuthConfig ? null : authConfig.Trim();
    }

    public void Rename(string name)
    {
        CheckRule(new StorageServerMustNotBeRemovedRule(IsRemoved));

        SetName(name);
    }

    // the files stay where they are, so only the address and the credentials of the same server change
    public void ChangeConnection(string url, EncryptedAuthConfig? authConfig)
    {
        CheckRule(new StorageServerMustNotBeRemovedRule(IsRemoved));

        SetConnection(url, authConfig);

        // the last scan may have failed because of the old connection
        LastScannedAt = null;
    }

    // the same credentials encrypted with another key, also of a removed server; the connection is the same
    public void RenewAuthConfig(EncryptedAuthConfig? authConfig)
    {
        EncryptedAuthConfig = authConfig;
    }

    // live plugins are counted by the handler, they are other aggregates
    public void Remove(int livePluginCount)
    {
        CheckRule(new StorageServerMustNotBeRemovedRule(IsRemoved));
        CheckRule(new DefaultServerCannotBeRemovedRule(IsDefault));
        CheckRule(new ServerWithPluginsCannotBeRemovedRule(livePluginCount));

        IsRemoved = true;

        AddDomainEvent(new StorageServerRemovedDomainEvent(Id));
    }

    // for a scan somebody asked for
    public void EnsureMayBeScanned(DateTime now, TimeSpan cooldown)
    {
        CheckRule(new StorageServerMustNotBeRemovedRule(IsRemoved));
        CheckRule(new StorageServerMustNotBeScannedRecentlyRule(LastScannedAt, now, cooldown));
    }

    public bool IsScanDue(DateTime now, TimeSpan interval)
    {
        return !IsRemoved && (LastScannedAt is null || now - LastScannedAt >= interval);
    }

    // a failed scan counts too, so a server that is down is not asked at every check
    public void MarkScanned(DateTime now)
    {
        CheckRule(new StorageServerMustNotBeRemovedRule(IsRemoved));

        LastScannedAt = now;
    }

    // changes the server, so a removal that counted no plugins a moment ago conflicts with the new one; the default server
    // cannot be removed, and plugins of different accounts added to it at once must not conflict
    internal void MarkPluginAdded(DateTime now)
    {
        if (!IsDefault)
            LastPluginAddedAt = now;
    }

    [MemberNotNull(nameof(Name))]
    private void SetName(string name)
    {
        CheckRule(new StorageServerNameMustBeProvidedRule(name));

        Name = name.Trim();
    }

    [MemberNotNull(nameof(Url))]
    private void SetConnection(string url, EncryptedAuthConfig? authConfig)
    {
        CheckRule(new StorageServerUrlMustBeAbsoluteRule(url));

        Url = url.Trim().TrimEnd('/');
        EncryptedAuthConfig = authConfig;
    }
}
