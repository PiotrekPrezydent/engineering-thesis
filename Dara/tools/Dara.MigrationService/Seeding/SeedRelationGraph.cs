using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Authorization.Infrastructure.RelationGraphs;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.MigrationService.Seeding;

// the relation graph of the host, built the same way: every module defines its resources, then Authorization builds
// the graph. The seed checks its tuples with it (RelationTuple.Create), like the handler of Authorization does
public static class SeedRelationGraph
{
    public static RelationGraph Build()
    {
        var builder = AuthorizationCompositionRoot.GetBuilder();
        new IdentityRelations().DefineIn(builder);
        new GroupsRelations().DefineIn(builder);
        new PluginsRelations().DefineIn(builder);
        return ((RelationGraphBuilder)builder).Build();
    }

    // the roots keep their definitions protected; only the relations are read, nothing of the module starts

    private sealed class IdentityRelations : IdentityCompositionRoot
    {
        public void DefineIn(IRelationGraphBuilder builder) => ConfigureRelations(builder);
    }

    private sealed class GroupsRelations() : GroupsCompositionRoot(clientConnections: null!)
    {
        public void DefineIn(IRelationGraphBuilder builder) => ConfigureRelations(builder);
    }

    private sealed class PluginsRelations : PluginsCompositionRoot
    {
        public void DefineIn(IRelationGraphBuilder builder) => ConfigureRelations(builder);
    }
}
