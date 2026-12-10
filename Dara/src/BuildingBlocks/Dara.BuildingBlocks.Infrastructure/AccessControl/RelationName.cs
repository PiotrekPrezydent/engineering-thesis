namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// e.g. owner; means something only together with its resource
public readonly record struct RelationName
{
    public string Value { get; }

    public RelationName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim().ToLowerInvariant();
    }

    public override string ToString() => Value;
}
