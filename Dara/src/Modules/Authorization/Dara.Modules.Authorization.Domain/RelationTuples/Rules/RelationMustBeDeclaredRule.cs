using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// a tuple of a relation no module declares, or with another subject type, is an error of the module that published it
public class RelationMustBeDeclaredRule : IBuisnessRule
{
    private readonly SchemaRelation? _declared;
    private readonly string _objectType;
    private readonly string _relation;
    private readonly string _subjectType;

    public RelationMustBeDeclaredRule(SchemaRelation? declared, string objectType, string relation, string subjectType)
    {
        _declared = declared;
        _objectType = objectType;
        _relation = relation;
        _subjectType = subjectType;
    }

    public string Message => $"no module declares relation {_objectType}#{_relation} with subjects of type {_subjectType}";

    public bool IsBroken()
    {
        return _declared is null || _declared.SubjectType != _subjectType;
    }
}
