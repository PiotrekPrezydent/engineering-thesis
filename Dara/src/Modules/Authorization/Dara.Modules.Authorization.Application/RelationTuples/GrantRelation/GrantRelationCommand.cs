using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;

// the sender (the calling client) puts a subject in a grantable relation to one object, e.g. an account as an editor
// of a plugin collection; ids in text form
public record GrantRelationCommand(Guid SenderId, string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)
    : ICommand;