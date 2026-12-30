using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.RelationTuples.IntegrationEvents;

// writes the relations of every module; the inbox saves them together with the processed message. A repeated or
// late change changes nothing: a member that left must not get its rights back from a message that waited for a retry.
// The sender is not checked: every module runs in this process and publishes from its own code, so a
// name of the module in the event would prove nothing; an undeclared type or relation is refused by the graph
internal class RelationTuplesChangedIntegrationEventHandler : IIntegrationEventHandler<RelationTuplesChangedIntegrationEvent>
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
            await ApplyAsync(change, integrationEvent.SourceSequence);
    }

    private async Task ApplyAsync(RelationChange change, long sourceSequence)
    {
        if (change.Kind == RelationChangeKind.RemoveObject)
        {
            await _tuples.RemoveObjectAsync(change.ObjectType, change.ObjectId);
            return;
        }

        var subject = new SubjectReference(change.SubjectType!, change.SubjectId!.Value);
        if (await _tuples.IsObjectRemovedAsync(change.ObjectType, change.ObjectId) || await _tuples.IsObjectRemovedAsync(subject.Type, subject.Id))
            return;

        var tuple = await FindOrCreateAsync(change.ObjectType, change.ObjectId, change.Relation!, subject);
        if (change.Kind == RelationChangeKind.Add)
            tuple.Add(sourceSequence);
        else
            tuple.Remove(sourceSequence);
    }

    // a removal can come before the addition it follows, so it also needs a tuple to remember its sequence
    private async Task<RelationTuple> FindOrCreateAsync(string objectType, Guid objectId, string relation, SubjectReference subject)
    {
        var existing = await _tuples.FindAsync(objectType, objectId, relation, subject);
        if (existing is not null)
            return existing;

        var tuple = RelationTuple.Create(_graph, objectType, objectId, relation, subject);
        await _tuples.AddAsync(tuple);
        return tuple;
    }
}
