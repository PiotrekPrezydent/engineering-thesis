namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// a kind of object the access is about, e.g. group; unique among all modules
public readonly record struct ResourceType
{
    public string Value { get; }

    public ResourceType(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.Contains(':') || value.Contains('#'))
            throw new ArgumentException($"Resource type '{value}' cannot contain ':' or '#'", nameof(value));

        Value = value.Trim().ToLowerInvariant();
    }

    public override string ToString() => Value;
}
