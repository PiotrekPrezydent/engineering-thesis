using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// a tuple only of a relation the graph has on the object, with a subject the relation allows
public class RelationMustBeDeclaredRule : IBusinessRule
{
    private readonly RelationGraph _graph;
    private readonly string _objectType;
    private readonly string _relation;
    private readonly SubjectReference _subject;

    public RelationMustBeDeclaredRule(RelationGraph graph, string objectType, string relation, SubjectReference subject)
    {
        _graph = graph;
        _objectType = objectType;
        _relation = relation;
        _subject = subject;
    }

    public string Message => $"No module declares relation {_objectType}#{_relation} with a subject like {_subject}";

    public bool IsBroken()
    {
        return !_graph.IsRelationAllowed(_objectType, _relation, _subject.Type, _subject.Relation);
    }
}
