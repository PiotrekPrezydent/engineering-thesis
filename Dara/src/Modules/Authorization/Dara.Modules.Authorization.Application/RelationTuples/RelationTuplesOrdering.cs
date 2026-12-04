namespace Dara.Modules.Authorization.Application.RelationTuples;

internal static class RelationTuplesOrdering
{
    // every change of the graph runs in the order the events arrived: an entity removed as a subject must not come back
    // by an older event of its relation that runs later; one queue is enough for the changes of a server this size
    public const string Key = "authorization:graph";
}
