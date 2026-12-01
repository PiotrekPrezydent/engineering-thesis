using System.Text.Json;

namespace Dara.Server.Modules.Orchestration.Domain.Types;

// a whole number; int, long, short and byte
public sealed record IntegerType : TypeDescription
{
    public long? Minimum { get; init; }
    public long? Maximum { get; init; }

    // a bound here needs the same or a stricter bound there
    public override bool Accepts(TypeDescription other)
    {
        return other is IntegerType i
            && NullFits(other)
            && (Minimum is null || i.Minimum >= Minimum)
            && (Maximum is null || i.Maximum <= Maximum);
    }

    private protected override void CollectValue(JsonElement value, string path, List<string> problems)
    {
        // 5.0 is not read as an integer by system.text.json on the client
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number))
        {
            problems.Add(Problem(path, "must be an integer"));
            return;
        }

        if (number < Minimum)
        {
            problems.Add(Problem(path, $"must be at least {Minimum}"));
        }

        if (number > Maximum)
        {
            problems.Add(Problem(path, $"must be at most {Maximum}"));
        }
    }
}
