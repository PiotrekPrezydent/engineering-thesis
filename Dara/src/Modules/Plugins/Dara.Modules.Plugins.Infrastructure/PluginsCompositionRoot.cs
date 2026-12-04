using Dara.BuildingBlocks.Application.Authorization;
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

    // the canvas of the owner (ADR-0035, points 14-16): the ladder owner > admin > authorized > viewer on the resources
    // of an account (server, collection, plugin) and of a client (installation); the module publishes the owners from
    // its facts, the api of Authorization the other rungs; rights flow from a parent to its children
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<StorageServerResource, StorageServerRelation, StorageServerPermission>(server =>
        {
            OfAccount(server.Relation(StorageServerRelation.Owner), StorageServerRelation.Viewer)
                .Includes(StorageServerRelation.Admin)
                .Manages(StorageServerRelation.Owner, StorageServerRelation.Admin, StorageServerRelation.Authorized, StorageServerRelation.Viewer)
                .EstablishedOn<StorageServerCreatedDomainEvent>(e => (e.StorageServerId.Value, e.OwnerId!.Value), e => e.OwnerId is not null);
            OfAccount(server.Relation(StorageServerRelation.Admin), StorageServerRelation.Viewer)
                .Grants(StorageServerPermission.Edit, StorageServerPermission.ManageAccess)
                .Includes(StorageServerRelation.Authorized)
                .Manages(StorageServerRelation.Authorized, StorageServerRelation.Viewer);
            OfAccount(server.Relation(StorageServerRelation.Authorized), StorageServerRelation.Viewer)
                .Grants(StorageServerPermission.Store)
                .Includes(StorageServerRelation.Viewer);
            OfAccount(server.Relation(StorageServerRelation.Viewer), StorageServerRelation.Viewer)
                .Grants(StorageServerPermission.Read);
        });

        options.AddResourcePolicy<PluginCollectionResource, PluginCollectionRelation, PluginCollectionPermission>(collection =>
        {
            OfAccount(collection.Relation(PluginCollectionRelation.Owner), PluginCollectionRelation.Viewer)
                .Includes(PluginCollectionRelation.Admin)
                .Manages(PluginCollectionRelation.Owner, PluginCollectionRelation.Admin, PluginCollectionRelation.Authorized, PluginCollectionRelation.Viewer)
                .EstablishedOn<CollectionCreatedDomainEvent>(e => (e.CollectionId.Value, e.CreatorId.Value));
            OfAccount(collection.Relation(PluginCollectionRelation.Admin), PluginCollectionRelation.Viewer)
                .Grants(PluginCollectionPermission.Edit, PluginCollectionPermission.ManageAccess)
                .Includes(PluginCollectionRelation.Authorized)
                .Manages(PluginCollectionRelation.Authorized, PluginCollectionRelation.Viewer);
            OfAccount(collection.Relation(PluginCollectionRelation.Authorized), PluginCollectionRelation.Viewer)
                .Grants(PluginCollectionPermission.AddPlugin)
                .Includes(PluginCollectionRelation.Viewer);
            OfAccount(collection.Relation(PluginCollectionRelation.Viewer), PluginCollectionRelation.Viewer)
                .Grants(PluginCollectionPermission.Read);

            collection.Relation(PluginCollectionRelation.Subscriber).From(PluginsAccessControl.IdentityUser)
                .Through(PluginsAccessControl.UserMainPanel).Through(PluginsAccessControl.UserAuthorizedClient)
                .Includes(PluginCollectionRelation.Viewer)
                .EstablishedOn<CollectionSubscribedDomainEvent>(e => (e.CollectionId.Value, e.UserId.Value))
                .RemovedOn<CollectionUnsubscribedDomainEvent>(e => (e.CollectionId.Value, e.UserId.Value));

            // the admins of the server administer the collections on it; authorized on the server only stores there
            collection.Relation(PluginCollectionRelation.Parent)
                .Through(StorageServerRelation.Admin, PluginCollectionRelation.Admin)
                .Through(StorageServerRelation.Viewer, PluginCollectionRelation.Viewer)
                .EstablishedOn<CollectionCreatedDomainEvent>(e => (e.CollectionId.Value, e.StorageServerId.Value));
        });

        options.AddResourcePolicy<PluginResource, PluginRelation, PluginPermission>(plugin =>
        {
            OfAccount(plugin.Relation(PluginRelation.Owner), PluginRelation.Viewer)
                .Grants(PluginPermission.Remove)
                .Includes(PluginRelation.Admin)
                .Manages(PluginRelation.Owner, PluginRelation.Admin, PluginRelation.Authorized, PluginRelation.Viewer);
            OfAccount(plugin.Relation(PluginRelation.Admin), PluginRelation.Viewer)
                .Grants(PluginPermission.ManageAccess)
                .Includes(PluginRelation.Authorized)
                .Manages(PluginRelation.Authorized, PluginRelation.Viewer);
            OfAccount(plugin.Relation(PluginRelation.Authorized), PluginRelation.Viewer)
                .Grants(PluginPermission.Edit, PluginPermission.Release)
                .Includes(PluginRelation.Viewer);
            OfAccount(plugin.Relation(PluginRelation.Viewer), PluginRelation.Viewer)
                .Grants(PluginPermission.Read);

            plugin.Relation(PluginRelation.Subscriber).From(PluginsAccessControl.IdentityClient).Through(PluginsAccessControl.ClientActor)
                .Includes(PluginRelation.Viewer)
                .EstablishedOn<PluginAddedToClientDomainEvent>(e => (e.PluginId.Value, e.ClientId.Value))
                .RemovedOn<PluginRemovedFromClientDomainEvent>(e => (e.PluginId.Value, e.ClientId.Value));

            // the client of an installation subscribes its plugin; the installation leaves with its tuples
            plugin.Relation(PluginRelation.Subscription)
                .Through(PluginInstallationRelation.Owner, PluginRelation.Subscriber)
                .EstablishedOn<PluginInstallationCreatedDomainEvent>(e => (e.PluginId.Value, e.InstallationId.Value));

            // the domain does not know who made a plugin: the ladder of its collection owns it
            plugin.Relation(PluginRelation.Parent)
                .Through(PluginCollectionRelation.Owner, PluginRelation.Owner)
                .Through(PluginCollectionRelation.Admin, PluginRelation.Admin)
                .Through(PluginCollectionRelation.Authorized, PluginRelation.Authorized)
                .Through(PluginCollectionRelation.Viewer, PluginRelation.Viewer)
                .EstablishedOn<PluginCreatedDomainEvent>(e => (e.PluginId.Value, e.CollectionId.Value));

            // a removed plugin stays as a row but is gone for authorization
            plugin.RemovedOn<PluginRemovedFromCollectionDomainEvent>(e => e.PluginId.Value);
        });

        options.AddResourcePolicy<PluginInstallationResource, PluginInstallationRelation, PluginInstallationPermission>(installation =>
        {
            installation.Relation(PluginInstallationRelation.Owner).From(PluginsAccessControl.IdentityClient).Through(PluginsAccessControl.ClientActor)
                .Grants(PluginInstallationPermission.ManageAccess)
                .Includes(PluginInstallationRelation.Authorized)
                .Manages(PluginInstallationRelation.Authorized, PluginInstallationRelation.Viewer)
                .EstablishedOn<PluginInstallationCreatedDomainEvent>(e => (e.InstallationId.Value, e.ClientId.Value));
            installation.Relation(PluginInstallationRelation.Authorized).From(PluginsAccessControl.IdentityClient).Through(PluginsAccessControl.ClientActor)
                .Manageable()
                .Grants(PluginInstallationPermission.Configure)
                .Includes(PluginInstallationRelation.Viewer);
            installation.Relation(PluginInstallationRelation.Viewer).From(PluginsAccessControl.IdentityClient).Through(PluginsAccessControl.ClientActor)
                .Manageable()
                .Grants(PluginInstallationPermission.Read);

            installation.RemovedOn<PluginInstallationRemovedDomainEvent>(e => e.InstallationId.Value);
        });
    }

    // a rung of the ladder of a resource of an account: the panel of the account holds it, every client of the account
    // views; the api of Authorization establishes and removes its tuples too
    private static RelationPolicyBuilder<TResource, TRelation, TPermission> OfAccount<TResource, TRelation, TPermission>(
        RelationPolicyBuilder<TResource, TRelation, TPermission> relation, TRelation viewer)
        where TResource : IAccessResource
        where TRelation : class, IResourceRelation<TResource>
        where TPermission : class, IResourcePermission<TResource>
    {
        return relation.From(PluginsAccessControl.IdentityUser)
            .Through(PluginsAccessControl.UserMainPanel)
            .Through(PluginsAccessControl.UserAuthorizedClient, viewer)
            .Manageable();
    }
}
