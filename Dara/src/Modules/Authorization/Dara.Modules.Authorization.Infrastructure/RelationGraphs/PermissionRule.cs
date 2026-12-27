using Dara.BuildingBlocks.Application.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Infrastructure.RelationGraphs;

// carries a rule of the domain through the builders of the modules, which do not know its type
internal sealed record PermissionRule(CompiledRule Rule) : IPermissionRule;
