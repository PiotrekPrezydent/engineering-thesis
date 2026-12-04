using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.Schema;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Dara.Modules.Authorization.Infrastructure.RoleAssignments;
using Dara.Modules.Authorization.Infrastructure.Schema;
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
        services.AddScoped<IAuthorizationSchemaRepository, AuthorizationSchemaRepository>();
        services.AddScoped<IRelationTupleRepository, RelationTupleRepository>();
        services.AddScoped<IRelationGraph, RelationGraph>();
        services.AddScoped<IRoleAssignmentRepository, RoleAssignmentRepository>();
        services.AddScoped<IRoleAssignmentChecker, RoleAssignmentChecker>();
        services.AddSingleton<AuthorizationSchemaProvider>();
        services.AddSingleton<IAuthorizationSchemaProvider>(sp => sp.GetRequiredService<AuthorizationSchemaProvider>());
    }

    // the definitions of all modules are known only in the host: the stored schema is compared with them at the start
    // (in memory, without Dara.MigrationService, it is written first)
    protected override void ConfigureRootServices(IServiceCollection rootServices)
    {
        var writesSchema = RunsInMemory;
        rootServices.AddSingleton<IHostedService>(sp => new AuthorizationSchemaStartup(this, sp, writesSchema));
    }

    // the server administrator: a role without tuples, assigned by the seed on every entity
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<ServerResource, ServerRelation, ServerPermission>(server =>
            server.Relation(ServerRelation.Admin).Grants(ServerPermission.Administer));
    }
}
