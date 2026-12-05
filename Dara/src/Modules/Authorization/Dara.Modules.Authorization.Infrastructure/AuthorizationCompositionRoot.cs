using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.Access;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Dara.Modules.Identity.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Authorization.Infrastructure;

public class AuthorizationCompositionRoot : ModuleCompositionRootBase
{
    protected override void ConfigureReferences(ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder builder)
    {
        builder
            .WithApplicationAssembly(IAuthorizationModule.ContainingAssembly)
            .WithInfrastructureAssembly(AuthorizationModule.ContainingAssembly)
            .WithDeclaredModuleInterface(IAuthorizationModule.AsTypeKey)
            .WithCompositionRoot(this);
    }

    protected override void ConfigureDataAccess(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder)
    {
        AddStandardDataAccess<AuthorizationContext>(builder);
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
        AddStandardMessaging<AuthorizationContext>(builder);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<IRelationTupleRepository, RelationTupleRepository>();
        services.AddScoped<IRelationGraph, RelationGraph>();
        services.AddSingleton<AccessSchemaProvider>();
        services.AddSingleton<IAccessSchemaProvider>(sp => sp.GetRequiredService<AccessSchemaProvider>());
    }

    // the schemas of all modules are known only in the host: joined and checked at its start
    protected override void ConfigureRootServices(IServiceCollection rootServices)
    {
        rootServices.AddSingleton<IHostedService>(sp => new AccessSchemaStartup(this, sp));
    }

    // the administrator of the server: a client the seed relates to the one server object
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<ServerResource, ServerRelation, ServerPermission>(server =>
            server.Relation(ServerRelation.Admin).Of(IdentityAccess.Client).Grants(ServerPermission.Administer));
    }
}