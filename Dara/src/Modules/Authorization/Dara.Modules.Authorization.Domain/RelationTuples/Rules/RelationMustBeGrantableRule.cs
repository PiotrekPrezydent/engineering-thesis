using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// only a relation its module marks Grantable (the editor of a collection) is granted and revoked by a caller; the facts
// of the modules (a creator, a member, the collection of a plugin) only by their events
public class RelationMustBeGrantableRule : IBuisnessRule
{
    private readonly SchemaRelation? _declared;
    private readonly string _objectType;
    private readonly string _relation;

    public RelationMustBeGrantableRule(SchemaRelation? declared, string objectType, string relation)
    {
        _declared = declared;
        _objectType = objectType;
        _relation = relation;
    }

    public string Message => $"Relation {_objectType}#{_relation} is not granted through the api, only its module publishes it";

    public bool IsBroken()
    {
        return _declared is not { Grantable: true };
    }
}
