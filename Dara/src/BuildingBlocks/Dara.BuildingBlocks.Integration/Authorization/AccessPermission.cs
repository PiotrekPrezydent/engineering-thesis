namespace Dara.BuildingBlocks.Integration.Authorization;

// a permission code "{resourceType}:{action}", e.g. "groups.group:read"; the host checks it (RequirePermission) and
// other modules point at it with an arrow, without knowing the resource type behind it
public interface IAccessPermission
{
    string Value { get; }
}

// a permission a module publishes for other modules in <Module>Access.cs of its Integration assembly, e.g.
// public static readonly AccessPermission GroupRead = new(Group, "read");
public sealed record AccessPermission : IAccessPermission
{
    public AccessPermission(string resourceType, string action)
    {
        Value = $"{resourceType}:{action}";
    }

    public string Value { get; }

    public override string ToString() => Value;
}
