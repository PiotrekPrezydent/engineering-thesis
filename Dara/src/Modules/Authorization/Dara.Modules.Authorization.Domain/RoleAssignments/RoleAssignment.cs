using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RoleAssignments.Rules;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Domain.RoleAssignments;

// an additional role (ADR-0035): a client holds a role on one entity of the type of the role (ObjectId, e.g. the id of
// a plugin) or on every entity of it (AllEntities, only the seed); for entities no relation joins to the client; it
// passes along the relations like a role a relation gives (checked on every level of an access path)
public class RoleAssignment : Entity, IAggregateRoot
{
    public static readonly string AllEntities = CallerAccess.AllEntities;

    public RoleAssignmentId Id { get; private set; }
    public string SubjectId { get; private set; }
    public string RoleCode { get; private set; }
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }

    private RoleAssignment() { }

    private RoleAssignment(string subjectId, SchemaRole role, string objectId)
    {
        Id = new RoleAssignmentId(Guid.NewGuid());
        SubjectId = subjectId;
        RoleCode = role.Code;
        ObjectType = role.EntityType;
        ObjectId = objectId;
    }

    public HeldRole ToHeldRole() => new(RoleCode, ObjectType, ObjectId);

    // by the seed: nobody grants it, so it may be on every entity
    public static RoleAssignment Assign(string subjectId, SchemaRole role, string objectId)
    {
        return new RoleAssignment(subjectId, role, objectId);
    }

    // by a client through the api: on one entity, where it manages access and holds a role that manages this role
    public static RoleAssignment Grant(string subjectId, SchemaRole role, string objectId, GranterAccess granter, IRoleAssignmentChecker checker)
    {
        var assignment = new RoleAssignment(subjectId, role, objectId);
        assignment.CheckGranter(granter);
        assignment.CheckRule(new RoleCannotBeAssignedTwiceRule(subjectId, role.Code, objectId, checker));
        return assignment;
    }

    // by a client through the api, on the same terms as a grant; the repository removes it afterwards
    public void Revoke(GranterAccess granter)
    {
        CheckGranter(granter);
    }

    private void CheckGranter(GranterAccess granter)
    {
        CheckRule(new GlobalRoleIsAssignedOnlyAutomaticallyRule(ObjectId == AllEntities));
        CheckRule(new GranterMustManageAccessRule(granter));
        CheckRule(new GranterMustManageTheRoleRule(granter, RoleCode));
    }
}
