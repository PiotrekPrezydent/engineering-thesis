using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;

// the calling client takes a subject out of a grantable relation
public record RevokeRelationCommand(Guid CallerId, ResourceType ObjectType, Guid ObjectId, RelationName Relation, SubjectTypeRef SubjectType, Guid SubjectId)
    : ICommand;
