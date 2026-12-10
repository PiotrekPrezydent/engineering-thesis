namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// reads the relations of a module again from its own entities, only facts that add a relation
public interface IRelationFactsRebuilder
{
    Task<IReadOnlyList<RelationFact>> GetCurrentFactsAsync();
}
