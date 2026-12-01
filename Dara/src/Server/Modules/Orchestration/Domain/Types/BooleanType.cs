using System.Text.Json;

namespace Dara.Server.Modules.Orchestration.Domain.Types;

// true or false
public sealed record BooleanType : TypeDescription
{
    public override bool Accepts(TypeDescription other)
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
