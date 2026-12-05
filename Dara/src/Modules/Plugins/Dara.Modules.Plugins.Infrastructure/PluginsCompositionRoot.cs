using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.ClientPluginRegistries.Events;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers.Events;
using Dara.Modules.Plugins.Domain.PluginCollections.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Identity.Integration;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Modules.Plugins.Infrastructure.Releases;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Plugins.Infrastructure;

public class PluginsCompositionRoot : ModuleCompositionRootBase
{
    // one handler per type of file storage server; the host gives them, a new type needs no change in the module
    public IReadOnlyList<IFileStorageHandler> StorageHandlers { get; init; } = [];

    protected override void ConfigureReferences(ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder builder)
    {
        builder
            .WithApplicationAssembly(IPluginsModule.ContainingAssembly)
            .WithInfrastructureAssembly(PluginsModule.ContainingAssembly)
            .WithDeclaredModuleInterface(IPluginsModule.AsTypeKey)
            .WithCompositionRoot(this);
    }

    protected override void ConfigureDataAccess(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder)
    {
        AddStandardDataAccess<PluginsContext>(builder);
    }

    protected override void ConfigureMediation(ModuleMediationConfiguration.ModuleMediationConfigurationBuilder builder)
    {
        AddStandardMediation(builder);
    }

    protected override void ConfigureProcessing(ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder builder)
    {
        AddStandardProcessing(builder);
    }

    protected override void ConfigureMessaging(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder)
    {
        AddStandardMessaging<PluginsContext>(builder);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IFileStorageHandlers>(new FileStorageHandlers(StorageHandlers));
        services.AddScoped<ReleaseFileStorage>();
        services.AddSingleton<IPluginAssemblyReader, MetadataPluginAssemblyReader>();
    }

    // the account that made a resource owns it (the panel of the account changes it, every client of the account reads
    // it), the owner grants editors and moderators through the api of Authorization, and rights flow down through
    // parent: server > collection > plugin; a client reads the plugins it added and uses its installations
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<StorageServerResource, StorageServerRelation, StorageServerPermission>(server =>
        {
            server.Relation(StorageServerRelation.Owner).Of(IdentityAccess.User)
                .Passes(IdentityAccess.UserRead).As(StorageServerPermission.Read)
                .Passes(IdentityAccess.UserManage).As(StorageServerPermission.Store, StorageServerPermission.Moderate,
                    StorageServerPermission.Edit, StorageServerPermission.ManageAccess)
                .EstablishedOn<StorageServerCreatedDomainEvent>(e => (e.StorageServerId.Value, e.OwnerId!.Value), e => e.OwnerId is not null);
            server.Relation(StorageServerRelation.Moderator).Of(IdentityAccess.User).Grantable()
                .Passes(IdentityAccess.UserRead).As(StorageServerPermission.Read)
                .Passes(IdentityAccess.UserManage).As(StorageServerPermission.Store, StorageServerPermission.Moderate);
        });

        options.AddResourcePolicy<PluginCollectionResource, PluginCollectionRelation, PluginCollectionPermission>(collection =>
        {
            collection.Relation(PluginCollectionRelation.Owner).Of(IdentityAccess.User)
                .Passes(IdentityAccess.UserRead).As(PluginCollectionPermission.Read)
                .Passes(IdentityAccess.UserManage).As(PluginCollectionPermission.AddPlugin, PluginCollectionPermission.Edit,
                    PluginCollectionPermission.ManageAccess)
                .EstablishedOn<CollectionCreatedDomainEvent>(e => (e.CollectionId.Value, e.CreatorId.Value));
            collection.Relation(PluginCollectionRelation.Editor).Of(IdentityAccess.User).Grantable()
                .Passes(IdentityAccess.UserRead).As(PluginCollectionPermission.Read)
                .Passes(IdentityAccess.UserManage).As(PluginCollectionPermission.AddPlugin);
            collection.Relation(PluginCollectionRelation.Subscriber).Of(IdentityAccess.User)
                .Passes(IdentityAccess.UserRead).As(PluginCollectionPermission.Read)
                .EstablishedOn<CollectionSubscribedDomainEvent>(e => (e.CollectionId.Value, e.UserId.Value))
                .RemovedOn<CollectionUnsubscribedDomainEvent>(e => (e.CollectionId.Value, e.UserId.Value));

            // whoever moderates the server changes the collections on it
            collection.Relation(PluginCollectionRelation.Parent).Of<StorageServerResource>()
                .Passes(StorageServerPermission.Moderate).As(PluginCollectionPermission.Read, PluginCollectionPermission.AddPlugin,
                    PluginCollectionPermission.Edit)
                .EstablishedOn<CollectionCreatedDomainEvent>(e => (e.CollectionId.Value, e.StorageServerId.Value));
        });

        options.AddResourcePolicy<PluginResource, PluginRelation, PluginPermission>(plugin =>
        {
            // the account that added the plugin owns it, also when it may only add plugins to the collection
            plugin.Relation(PluginRelation.Owner).Of(IdentityAccess.User)
                .Passes(IdentityAccess.UserRead).As(PluginPermission.Read)
                .Passes(IdentityAccess.UserManage).As(PluginPermission.Edit, PluginPermission.Release, PluginPermission.Remove,
                    PluginPermission.ManageAccess)
                .EstablishedOn<PluginCreatedDomainEvent>(e => (e.PluginId.Value, e.CreatorId.Value));
            plugin.Relation(PluginRelation.Editor).Of(IdentityAccess.User).Grantable()
                .Passes(IdentityAccess.UserRead).As(PluginPermission.Read)
                .Passes(IdentityAccess.UserManage).As(PluginPermission.Edit, PluginPermission.Release);
            plugin.Relation(PluginRelation.Subscriber).Of(IdentityAccess.Client)
                .Grants(PluginPermission.Read)
                .EstablishedOn<PluginAddedToClientDomainEvent>(e => (e.PluginId.Value, e.ClientId.Value))
                .RemovedOn<PluginRemovedFromClientDomainEvent>(e => (e.PluginId.Value, e.ClientId.Value));
            plugin.Relation(PluginRelation.Parent).Of<PluginCollectionResource>()
                .Passes(PluginCollectionPermission.Read).As(PluginPermission.Read)
                .Passes(PluginCollectionPermission.Edit).As(PluginPermission.Edit, PluginPermission.Release, PluginPermission.Remove)
                .Passes(PluginCollectionPermission.ManageAccess).As(PluginPermission.ManageAccess)
                .EstablishedOn<PluginCreatedDomainEvent>(e => (e.PluginId.Value, e.CollectionId.Value));

            // a removed plugin stays as a row but is gone for authorization
            plugin.RemovedOn<PluginRemovedFromCollectionDomainEvent>(e => e.PluginId.Value);
        });

        options.AddResourcePolicy<PluginInstallationResource, PluginInstallationRelation, PluginInstallationPermission>(installation =>
        {
            installation.Relation(PluginInstallationRelation.Client).Of(IdentityAccess.Client)
                .Grants(PluginInstallationPermission.Read, PluginInstallationPermission.Configure)
                .EstablishedOn<PluginInstallationCreatedDomainEvent>(e => (e.InstallationId.Value, e.ClientId.Value));

            installation.RemovedOn<PluginInstallationRemovedDomainEvent>(e => e.InstallationId.Value);
        });
    }
}