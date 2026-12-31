using System.Diagnostics.CodeAnalysis;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Events;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Rules;

namespace Dara.Modules.Plugins.Domain.Plugins;

// stable identity of a plugin on a file storage server: every uploaded release and what people wrote about its methods
public class Plugin : Entity, IAggregateRoot
{
    public PluginId Id { get; private set; }

    // the files of every release lie there
    public FileStorageServerId ServerId { get; private set; }

    // the account that added the plugin, only it publishes releases
    public UserId OwnerId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    // soft delete, queued commands and run history still point at the plugin
    public bool IsRemoved { get; private set; }

    public PluginReleaseId CurrentReleaseId { get; private set; }

    // the newest documentation of the current release
    public PluginDocumentationId CurrentDocumentationId { get; private set; }

    public PluginRelease CurrentRelease => _releases.Single(r => r.Id == CurrentReleaseId);

    // installations may use older releases, so every release stays
    public IReadOnlyList<PluginRelease> Releases => _releases.AsReadOnly();
    private List<PluginRelease> _releases;

    // every release has at least one, an edit adds the next one; installations keep the one they accepted, so every one stays
    public IReadOnlyList<PluginDocumentation> Documentations => _documentations.AsReadOnly();
    private List<PluginDocumentation> _documentations;

    // ef core fills the properties
#pragma warning disable CS8618
    private Plugin() { }
#pragma warning restore CS8618

    private Plugin(FileStorageServer server, UserId ownerId, IReadOnlyList<Plugin> ownerPlugins, string name, string? description,
        AssemblyContents contents, DateTime now, IReadOnlyList<MethodDocumentation>? documentation)
    {
        Id = new PluginId(Guid.NewGuid());
        ServerId = server.Id;
        OwnerId = ownerId;
        _releases = [];
        _documentations = [];

        SetDetails(ownerPlugins, name, description);
        AddRelease(server, contents, documentation ?? [], now);
        server.MarkPluginAdded(now);

        AddDomainEvent(new PluginCreatedDomainEvent(Id, ServerId, OwnerId));
    }

    // owner plugins are the plugins of the owner on this server the handler loaded, removed ones free their names; without
    // documentation the methods have no descriptions until someone writes them
    public static Plugin Create(FileStorageServer server, UserId ownerId, IReadOnlyList<Plugin> ownerPlugins, string name,
        string? description, AssemblyContents contents, DateTime now, IReadOnlyList<MethodDocumentation>? documentation = null)
    {
        return new Plugin(server, ownerId, ownerPlugins, name, description, contents, now, documentation);
    }

    public PluginRelease? FindRelease(PluginReleaseId releaseId)
    {
        return _releases.FirstOrDefault(r => r.Id == releaseId);
    }

    public PluginDocumentation? FindDocumentation(PluginDocumentationId documentationId)
    {
        return _documentations.FirstOrDefault(d => d.Id == documentationId);
    }

    // the newest one of the release, also of an older release a client still has
    public PluginDocumentation GetDocumentationFor(PluginReleaseId releaseId)
    {
        return releaseId == CurrentReleaseId
            ? _documentations.Single(d => d.Id == CurrentDocumentationId)
            : _documentations.Where(d => d.ReleaseId == releaseId).OrderBy(d => d.CreatedAt).Last();
    }

    // the new release becomes current; without documentation it gets a copy of the previous one that fits its methods
    public void UploadRelease(FileStorageServer server, AssemblyContents contents, DateTime now,
        IReadOnlyList<MethodDocumentation>? documentation = null)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));
        CheckRule(new ReleaseMustBeStoredOnPluginServerRule(ServerId, server.Id));

        AddRelease(server, contents, documentation ?? GetDocumentationFor(CurrentReleaseId).CopyFor(contents.Methods), now);

        AddDomainEvent(new PluginReleasePublishedDomainEvent(Id, CurrentReleaseId));
    }

    public void ChangeDetails(IReadOnlyList<Plugin> ownerPlugins, string name, string? description)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));

        SetDetails(ownerPlugins, name, description);
    }

    // the whole documentation of the current release, older releases keep theirs; the same text again is no change, the
    // other accounts would be asked to accept an update without a difference
    public void ChangeDocumentation(IReadOnlyList<MethodDocumentation> methods, DateTime now)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));

        if (GetDocumentationFor(CurrentReleaseId).HasSameContent(methods))
            return;

        AddDocumentation(CurrentRelease, methods, now);

        AddDomainEvent(new PluginDocumentationChangedDomainEvent(Id));
    }

    // installations go by internal commands, one per client, the row stays as removed
    public void Remove()
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));

        IsRemoved = true;

        AddDomainEvent(new PluginRemovedDomainEvent(Id, ServerId));
    }

    [MemberNotNull(nameof(Name))]
    private void SetDetails(IReadOnlyList<Plugin> ownerPlugins, string name, string? description)
    {
        CheckRule(new PluginNameMustBeValidRule(name));
        CheckRule(new PluginNameMustBeUniqueOnServerRule(
            ownerPlugins.Where(p => p.ServerId == ServerId && p.OwnerId == OwnerId && p.Id != Id).ToList(), name));

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    [MemberNotNull(nameof(CurrentReleaseId), nameof(CurrentDocumentationId))]
    private void AddRelease(FileStorageServer server, AssemblyContents contents, IReadOnlyList<MethodDocumentation> documentation, DateTime now)
    {
        CheckRule(new StorageServerMustNotBeRemovedRule(server.IsRemoved));
        CheckRule(new PluginHashMustBeSha256Rule(contents.Hash));
        CheckRule(new ReleaseMustDifferFromEarlierRule(_releases, contents.Hash));
        CheckRule(new MethodKeysMustBeUniqueRule(contents.Methods));

        var release = PluginRelease.Create(contents, OwnerId, Id, now);
        AddDocumentation(release, documentation, now);

        _releases.Add(release);
        CurrentReleaseId = release.Id;
    }

    [MemberNotNull(nameof(CurrentDocumentationId))]
    private void AddDocumentation(PluginRelease release, IReadOnlyList<MethodDocumentation> methods, DateTime now)
    {
        CheckRule(new DescribedKeysMustBeUniqueRule(methods));

        foreach (var method in methods)
        {
            CheckRule(new MethodMustExistRule(release, method.MethodKey));
            foreach (var parameter in method.Parameters)
            {
                CheckRule(new ParameterMustExistRule(release, method.MethodKey, parameter.ParameterName));
            }
        }

        var documentation = PluginDocumentation.Create(release.Id, methods, now);
        _documentations.Add(documentation);
        CurrentDocumentationId = documentation.Id;
    }
}
