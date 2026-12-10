using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.ApplyRelationFacts;

// the last SourceSequence applied to every relation and to every removed object, separately for each module: the queues
// may deliver messages out of order, and a late fact must not bring back what a newer one removed
public interface IAppliedFactSequences
{
    // false when the module changed the same relation, or removed its object or its subject, with a newer sequence;
    // otherwise remembers the sequence. An equal one passes: the facts of one message share it and come in their order
    public Task<bool> TryAdvanceAsync(string module, long sourceSequence, RelationFactData fact);
}
