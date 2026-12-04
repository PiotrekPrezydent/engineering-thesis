using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;

// the sender takes a subject out of a relation managed through the api (ADR-0035, point 14)
public record RevokeRelationCommand(Guid SenderId, string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)
    : ICommand;
