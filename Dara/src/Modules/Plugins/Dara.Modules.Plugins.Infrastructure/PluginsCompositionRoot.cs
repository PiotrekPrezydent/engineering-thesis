using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Outbound;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.AccessControl;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Infrastructure.Files;
using Dara.Modules.Plugins.Infrastructure.FileStorageServers.Workers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Dara.Modules.Plugins.Infrastructure.Releases;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsAuth.Permissions;
using static Dara.Modules.Plugins.Application.AccessControl.PluginsAuth.Relations;

namespace Dara.Modules.Plugins.Infrastructure;

public class PluginsCompositionRoot : ModuleCompositionRootBase<IPluginsModule, PluginsModule, PluginsContext>
{
    // one handler per type of file storage server; null: the supported ones, tests give a handler in memory
    public IReadOnlyList<IFileStorageHandler>? StorageHandlers { get; init; }

    public override string ModuleName => "Plugins";

    protected override void ConfigureRelations(IRelationGraphBuilder graphBuilder)
    {
        graphBuilder.DefineResource(PluginsAuth.Subscriber);

        graphBuilder.DefineResource(PluginsAuth.StorageServer)
            .AddRelation(Owner, PluginsAuth.User)
            .AddRelation(Reader, PluginsAuth.User)
            .AddPermission(GetStorageServer, p => p.AnyOf(p.Traverse(Owner, GetUser), p.Traverse(Reader, GetUser)))
            .AddPermission(StorePlugin, p => p.Traverse(Owner, ManageUser))
            .AddPermission(ChangeStorageServer, p => p.Traverse(Owner, ManageUser))
            .AddPermission(RemoveStorageServer, p => p.Traverse(Owner, ManageUser))
            .AddPermission(GrantStorageServerReader, p => p.Traverse(Owner, ManageUser));

        // the owner of the server sees and removes the plugins on it, but never publishes code for devices of other accounts
        graphBuilder.DefineResource(PluginsAuth.Plugin)
            .AddRelation(Owner, PluginsAuth.User)
            .AddRelation(Parent, PluginsAuth.StorageServer)
            .AddRelation(Reader, PluginsAuth.User)
            .AddPermission(GetPlugin, p => p.AnyOf(
                p.Traverse(Owner, GetUser),
                p.Traverse(Reader, GetUser),
                p.Traverse(Parent, GetStorageServer)))
            .AddPermission(InstallPlugin, p => p.Permission(GetPlugin))
            .AddPermission(ChangePlugin, p => p.Traverse(Owner, ManageUser))
            .AddPermission(ChangePluginDocumentation, p => p.Traverse(Owner, ManageUser))
            .AddPermission(PublishPluginRelease, p => p.Traverse(Owner, ManageUser))
            .AddPermission(RemovePlugin, p => p.AnyOf(p.Traverse(Owner, ManageUser), p.Traverse(Parent, ChangeStorageServer)))
            .AddPermission(GrantPluginReader, p => p.Traverse(Owner, ManageUser));

        // the panel changes an installation acting as its client
        graphBuilder.DefineResource(PluginsAuth.PluginInstallation)
            .AddRelation(Subscriber, PluginsAuth.Subscriber)
            .AddPermission(GetPluginInstallation, p => p.Relation(Subscriber))
            .AddPermission(ChangePluginInstallation, p => p.Relation(Subscriber))
            .AddPermission(RemovePluginInstallation, p => p.Relation(Subscriber));
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Scoped<ICommandExecutor, UnusedFileCleaningCommandExecutor>());
        services.AddSingleton(ModuleSection.Get<PluginsOptions>() ?? new PluginsOptions());
        services.AddOutbound(ModuleSection);
        services.AddSecretProtection(Configuration);
        services.AddSingleton<IFileStorageHandlers>(sp => new FileStorageHandlers(
            StorageHandlers ?? SupportedFileStorage.Create(sp.GetRequiredService<OutboundHttpHandlerFactory>())));
        services.AddScoped<ReleaseFileStorage>();
        services.AddSingleton<IPluginAssemblyReader, MetadataPluginAssemblyReader>();

        services.AddSingleton<DefaultStorageServerScanWorker>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<DefaultStorageServerScanWorker>());
    }
}
