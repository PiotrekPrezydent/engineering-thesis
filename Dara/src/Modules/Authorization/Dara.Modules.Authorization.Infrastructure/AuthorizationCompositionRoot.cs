using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Infrastructure.Persistence;
using Dara.Modules.Authorization.Infrastructure.RelationGraphs;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Authorization.Infrastructure;

public class AuthorizationCompositionRoot : ModuleCompositionRootBase<IAuthorizationModule, AuthorizationModule, AuthorizationContext>
{
    private RelationGraph _relationGraph = null!;

    // the host gives one builder to every module and initializes this module last, when the others have filled it
    public static IRelationGraphBuilder GetBuilder() => new RelationGraphBuilder();

    public override string ModuleName => "Authorization";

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
