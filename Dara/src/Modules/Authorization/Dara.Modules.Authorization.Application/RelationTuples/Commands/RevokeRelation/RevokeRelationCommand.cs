using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;

// the calling client takes a subject out of a grantable relation
public record RevokeRelationCommand(Guid CallerId, string ObjectType, Guid ObjectId, string Relation, string SubjectType, Guid SubjectId) : ICommand;
