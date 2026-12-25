using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.Events;

// writes the relations of every module; the inbox saves them together with the processed message. A repeated change
// changes nothing. The sender is not checked: every module runs in this process and publishes from its own code, so a
// name of the module in the event would prove nothing; an undeclared type or relation is refused by the graph
public class RelationTuplesChangedIntegrationEventHandler : IIntegrationEventHandler<RelationTuplesChangedIntegrationEvent>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly RelationGraph _graph;

    public RelationTuplesChangedIntegrationEventHandler(IRelationTupleRepository tuples, RelationGraph graph)
    {
        _tuples = tuples;
        _graph = graph;
    }

    public async Task HandleAsync(RelationTuplesChangedIntegrationEvent integrationEvent)
    {
        foreach (var change in integrationEvent.Changes)
            await ApplyAsync(change);
    }

    private async Task ApplyAsync(RelationChange change)
    {
        if (change.Kind == RelationChangeKind.RemoveObject)
        {
            await _tuples.RemoveByObjectAsync(change.ObjectType, change.ObjectId);
            return;
        }

        var relation = change.Relation!;
        var subject = new SubjectReference(change.SubjectType!, change.SubjectId!.Value);
        var existing = await _tuples.FindAsync(change.ObjectType, change.ObjectId, relation, subject);

        if (change.Kind == RelationChangeKind.Add && existing is null)
            await _tuples.AddAsync(RelationTuple.Create(_graph, change.ObjectType, change.ObjectId, relation, subject));
        else if (change.Kind == RelationChangeKind.Remove && existing is not null)
            _tuples.Remove(existing);
    }
}
