using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;

// the sender takes a subject out of a grantable relation
public record RevokeRelationCommand(Guid SenderId, string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)
    : ICommand;