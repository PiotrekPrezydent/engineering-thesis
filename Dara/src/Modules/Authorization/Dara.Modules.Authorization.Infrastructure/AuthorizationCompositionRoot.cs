using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Dara.Modules.Authorization.Infrastructure.RelationGraphs;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Authorization.Infrastructure;

public class AuthorizationCompositionRoot : ModuleCompositionRootBase
{
    private RelationGraph _relationGraph = null!;

    // the host gives one builder to every module and initializes this module last, when the others have filled it
    public static IRelationGraphBuilder GetBuilder() => new RelationGraphBuilder();

    public override string ModuleName => "Authorization";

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

    // defines nothing, only builds what the other modules defined; a wrong graph stops the host here
    protected override void ConfigureRelations(IRelationGraphBuilder graphBuilder)
    {
        _relationGraph = ((RelationGraphBuilder)graphBuilder).Build();
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_relationGraph);
        services.AddScoped<IRelationTupleReader, RelationTupleReader>();
    }
}
