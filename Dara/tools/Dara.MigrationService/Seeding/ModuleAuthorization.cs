using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure;
using Dara.Modules.Orchestration.Infrastructure.AgentRuns.Generation;
using Dara.Modules.Plugins.Infrastructure;

namespace Dara.MigrationService.Seeding;

// the access policies of every module of the api (ConfigureAccessControl of its composition root), built and checked
// like at the start of the api; the seed establishes its relations with them
public static class ModuleAuthorization
{
    public static IReadOnlyList<ModuleAccessSchema> Modules { get; } =
    [
        new AuthorizationCompositionRoot().DescribeAccessControl(),
        new IdentityCompositionRoot().DescribeAccessControl(),
        new GroupsCompositionRoot().DescribeAccessControl(),
        new PluginsCompositionRoot().DescribeAccessControl(),
        new OrchestrationCompositionRoot([], new ExecutionPlanGeneratorOptions()).DescribeAccessControl()
    ];

    public static AccessSchema Build()
    {
        return AccessSchemaDefinitions.ToSchema(Modules);
    }
}