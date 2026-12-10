using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Infrastructure.Persistence.Schema;

// the schema of all modules as rows; AccessSchemaRepository replaces all of them in one save, so no foreign keys: their
// cascade would take the new rows with the replaced ones
public class AccessResourceRow
{
    public required string Name { get; init; }
}

public class AccessRelationRow
{
    public required string ResourceName { get; init; }
    public required string Name { get; init; }

    // user or group#member, like the subject type of a tuple
    public required IReadOnlyList<string> AllowedSubjects { get; init; }
}

public class AccessPermissionRow
{
    public required string Name { get; init; }
    public required string ResourceName { get; init; }
    public required PermissionExpression Expression { get; init; }
}

// the only row of its table: which schema the other rows are
public class AccessSchemaStateRow
{
    public const int OnlyId = 1;

    public int Id { get; init; } = OnlyId;
    public required string Fingerprint { get; init; }
}
