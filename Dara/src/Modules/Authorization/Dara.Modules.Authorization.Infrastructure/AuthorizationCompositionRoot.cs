using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.ApplyRelationFacts;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Dara.Modules.Authorization.Infrastructure.Persistence.Schema;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Authorization.Infrastructure;

public class AuthorizationCompositionRoot : ModuleCompositionRootBase
{
    private readonly string _expectedSchemaFingerprint;

    // the fingerprint of the merged access schema of the modules of this host; the schema itself comes from the database
    public AuthorizationCompositionRoot(string expectedSchemaFingerprint)
    {
        _expectedSchemaFingerprint = expectedSchemaFingerprint;
    }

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
        services.AddSingleton<AccessSchemaStore>();
        services.AddSingleton<IHostedService>(sp => ActivatorUtilities.CreateInstance<AccessSchemaStartup>(sp, _expectedSchemaFingerprint));
        services.AddScoped<IAccessSchemaRepository, AccessSchemaRepository>();
        services.AddScoped<IAppliedFactSequences, AppliedFactSequences>();
        services.AddScoped<IRelationGraph, RelationGraph>();
    }
}
