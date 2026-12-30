using Dara.Contracts.Authorization.Responses;
using Dara.Modules.Authorization.Application.Access.Queries.Dtos;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;

namespace Dara.Api.Modules.Authorization.Mapping;

// the object of a tuple is the resource of the contract (resourceType, resourceId)
public static class AuthorizationResponses
{
    public static AccessResourceResponse ToResponse(this AccessResourceDto resource)
    {
        return new AccessResourceResponse(resource.Type, resource.Relations.Select(r => r.ToResponse()).ToList(),
            resource.Permissions.Select(p => p.ToResponse()).ToList());
    }

    public static AccessRelationResponse ToResponse(this AccessRelationDto relation)
    {
        return new AccessRelationResponse(relation.Name, relation.AllowedSubjects);
    }

    public static AccessPermissionResponse ToResponse(this AccessPermissionDto permission)
    {
        return new AccessPermissionResponse(permission.Name, permission.Expression);
    }

    public static RelationTupleResponse ToResponse(this RelationTupleDto tuple)
    {
        return new RelationTupleResponse(tuple.ObjectType, tuple.ObjectId, tuple.Relation, tuple.SubjectType, tuple.SubjectId,
            tuple.SubjectRelation);
    }
}
