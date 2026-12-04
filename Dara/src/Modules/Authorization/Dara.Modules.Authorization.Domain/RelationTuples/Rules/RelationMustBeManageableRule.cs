using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// only a relation the schema marks as managed through the api (Admin, Authorized, Viewer of a resource) is
// established and removed by a caller; the facts of the modules (a creator, a parent, a member) only by their events
public class RelationMustBeManageableRule : IBuisnessRule
{
    private readonly SchemaRelation? _declared;
    private readonly string _objectType;
    private readonly string _relation;

    public RelationMustBeManageableRule(SchemaRelation? declared, string objectType, string relation)
    {
        _declared = declared;
        _objectType = objectType;
        _relation = relation;
    }

    public string Message => $"Relation {_objectType}#{_relation} is not managed through the api, only its module publishes it";

    public bool IsBroken()
    {
        return _declared is not { Manageable: true };
    }
}
