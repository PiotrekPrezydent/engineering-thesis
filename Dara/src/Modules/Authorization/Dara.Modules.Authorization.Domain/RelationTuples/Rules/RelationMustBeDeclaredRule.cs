namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// a tuple only of a relation the schema has on the object, with a subject the relation allows
public class RelationMustBeDeclaredRule : IBusinessRule
{
    private readonly bool _isDeclared;
    private readonly string _objectType;
    private readonly string _relation;
    private readonly string _subjectType;

    public RelationMustBeDeclaredRule(bool isDeclared, string objectType, string relation, string subjectType)
    {
        _isDeclared = isDeclared;
        _objectType = objectType;
        _relation = relation;
        _subjectType = subjectType;
    }

    public string Message => $"No module declares relation {_objectType}#{_relation} with subjects of type {_subjectType}";

    public bool IsBroken()
    {
        return !_isDeclared;
    }
}
