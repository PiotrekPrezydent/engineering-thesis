using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;

// the calling client puts a subject in a grantable relation to one object, e.g. an account as a reader of a plugin;
// granting it again changes nothing
public record GrantRelationCommand(Guid CallerId, ResourceType ObjectType, Guid ObjectId, RelationName Relation, SubjectTypeRef SubjectType, Guid SubjectId)
    : ICommand;
