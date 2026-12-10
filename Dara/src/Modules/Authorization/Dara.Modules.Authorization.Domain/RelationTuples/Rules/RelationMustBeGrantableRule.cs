namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// a caller gives only a relation whose resource has the permission grant_{resource}_{relation} (the reader of a
// plugin); every other relation comes only from the facts of its module
public class RelationMustBeGrantableRule : IBusinessRule
{
    private readonly bool _isGrantable;
    private readonly string _objectType;
    private readonly string _relation;

    public RelationMustBeGrantableRule(bool isGrantable, string objectType, string relation)
    {
        _isGrantable = isGrantable;
        _objectType = objectType;
        _relation = relation;
    }

    public string Message => $"Relation {_objectType}#{_relation} is not granted through the api, only its module publishes it";

    public bool IsBroken()
    {
        return !_isGrantable;
    }
}
