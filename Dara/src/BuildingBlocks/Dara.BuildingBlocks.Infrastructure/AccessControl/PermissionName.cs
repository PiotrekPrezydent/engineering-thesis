namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// e.g. get_group; means something only together with its resource
public readonly record struct PermissionName
{
    public string Value { get; }

    public PermissionName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim().ToLowerInvariant();
    }

    public override string ToString() => Value;
}
