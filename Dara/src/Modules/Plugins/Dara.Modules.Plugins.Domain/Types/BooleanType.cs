using System.Text.Json;

namespace Dara.Modules.Plugins.Domain.Types;

// true or false
public sealed record BooleanType : TypeDescriptor
{
    public override bool Accepts(TypeDescriptor other)
    {
        return other is BooleanType && NullFits(other);
    }

    private protected override void CollectValue(JsonElement value, string path, List<string> problems)
    {
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            problems.Add(Problem(path, "must be true or false"));
        }
    }
}
