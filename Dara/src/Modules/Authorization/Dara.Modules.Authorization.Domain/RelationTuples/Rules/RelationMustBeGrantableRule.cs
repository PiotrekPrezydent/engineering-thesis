using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// a caller gives only a relation whose resource has the permission grant_{resource}_{relation} (the reader of a
// plugin)
public class RelationMustBeGrantableRule : IBusinessRule
{
    private readonly RelationGraph _graph;
    private readonly string _objectType;
    private readonly string _relation;

    public RelationMustBeGrantableRule(RelationGraph graph, string objectType, string relation)
    {
        _graph = graph;
        _objectType = objectType;
        _relation = relation;
    }

    public string Message => $"Relation {_objectType}#{_relation} is not granted through the api";

    public bool IsBroken()
    {
        return _graph.FindGrantPermission(_objectType, _relation) is null;
    }
}
