using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;

// the sender (the calling client) puts a subject in a relation managed through the api to one entity, e.g. a user as
// the Admin of a plugin collection (ADR-0035, point 14); ids in text form
public record GrantRelationCommand(Guid SenderId, string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)
    : ICommand;
