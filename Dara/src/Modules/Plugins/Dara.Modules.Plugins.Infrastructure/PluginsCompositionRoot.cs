using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;
using Dara.Modules.Plugins.Infrastructure.AccessControl;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Dara.Modules.Plugins.Infrastructure.Releases;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Plugins.Infrastructure;

public class PluginsCompositionRoot : ModuleCompositionRootBase
{
    // one handler per supported type of file storage server; tests replace them with a handler in memory
    public IReadOnlyList<IFileStorageHandler> StorageHandlers { get; init; } = SupportedFileStorage.Handlers;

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

    // the domain events know nothing about relations, only this map does; a removed object loses the granted readers too
    protected override void ConfigureRelationFacts(RelationFactsConfigurationBuilder builder)
    {
        builder.On<StorageServerRegisteredDomainEvent>(e => [
            RelationFact.Add(PluginsResources.StorageServer.Ref(e.StorageServerId), PluginsRelations.Owner, IdentityNames.User.Ref(e.OwnerId))
        ]);
        builder.On<StorageServerRemovedDomainEvent>(e => [RelationFact.RemoveObject(PluginsResources.StorageServer.Ref(e.StorageServerId))]);

        builder.On<PluginCreatedDomainEvent>(e => [
            RelationFact.Add(PluginsResources.Plugin.Ref(e.PluginId), PluginsRelations.Owner, IdentityNames.User.Ref(e.OwnerId)),
            RelationFact.Add(PluginsResources.Plugin.Ref(e.PluginId), PluginsRelations.Parent, PluginsResources.StorageServer.Ref(e.ServerId))
        ]);
        builder.On<PluginRemovedDomainEvent>(e => [RelationFact.RemoveObject(PluginsResources.Plugin.Ref(e.PluginId))]);

        builder.On<PluginInstallationCreatedDomainEvent>(e => [
            RelationFact.Add(
                PluginsResources.PluginInstallation.Ref(e.InstallationId), PluginsRelations.Subscriber, PluginsResources.Subscriber.Ref(e.SubscriberId))
        ]);
        builder.On<PluginInstallationRemovedDomainEvent>(e => [
            RelationFact.RemoveObject(PluginsResources.PluginInstallation.Ref(e.InstallationId))
        ]);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(ModuleSection.Get<PluginsOptions>() ?? new PluginsOptions());
        services.AddSingleton<IFileStorageHandlers>(new FileStorageHandlers(StorageHandlers));
        services.AddScoped<ReleaseFileStorage>();
        services.AddSingleton<IPluginAssemblyReader, MetadataPluginAssemblyReader>();
    }
}
