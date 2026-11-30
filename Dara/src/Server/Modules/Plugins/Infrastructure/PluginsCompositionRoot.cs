using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.Server.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Server.Modules.Plugins.Application;
using Dara.Server.Modules.Plugins.Application.Files;
using Dara.Server.Modules.Plugins.Application.Releases;
using Dara.Server.Modules.Plugins.Infrastructure.Files;
using Dara.Server.Modules.Plugins.Infrastructure.Releases;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Server.Modules.Plugins.Infrastructure;

public class PluginsCompositionRoot : ModuleCompositionRootBase
{
    // where uploaded .dll files are kept
    public PluginFilesOptions FilesOptions { get; init; } = new();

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
        services.AddSingleton(FilesOptions);
        services.AddSingleton<IPluginFileStore, DiskPluginFileStore>();
        services.AddSingleton<IPluginAssemblyReader, MetadataPluginAssemblyReader>();
    }
}
