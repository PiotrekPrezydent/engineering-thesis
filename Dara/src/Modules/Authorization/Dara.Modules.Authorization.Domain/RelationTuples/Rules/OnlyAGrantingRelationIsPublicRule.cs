using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// "*" as the subject means every caller holds the roles the relation grants (public access); a relation that only
// passes roles of its subjects has no "every subject" to pass from, and an object is always one entity
public class OnlyAGrantingRelationIsPublicRule : IBuisnessRule
{
    private readonly SchemaRelation? _declared;
    private readonly string _objectId;
    private readonly string _subjectId;

    public OnlyAGrantingRelationIsPublicRule(SchemaRelation? declared, string objectId, string subjectId)
    {
        _declared = declared;
        _objectId = objectId;
        _subjectId = subjectId;
    }

    public string Message => "only a relation that grants roles takes every subject (\"*\"), and an object is one entity";

    public bool IsBroken()
    {
        return _objectId == CallerAccess.AllEntities
            || (_subjectId == CallerAccess.AllEntities && (_declared is null || _declared.GrantCodes.Count == 0));
    }
}
