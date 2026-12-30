namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// how the repository remembers an object its module removed for good; ids are not used again, so a change of its
// relations that comes later is late
public record RemovedObject(string ObjectType, string ObjectId);
