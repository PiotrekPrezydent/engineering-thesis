using System.Text.Json;

namespace Dara.Server.Modules.Orchestration.Domain.Types;

// a list, every item of one type; the reader does not give lists yet
public sealed record ArrayType(TypeDescription Items) : TypeDescription
{
    public int? MinItems { get; init; }
    public int? MaxItems { get; init; }

    public override bool Accepts(TypeDescription other)
    {
        return other is ArrayType a
            && NullFits(other)
            && Items.Accepts(a.Items)
            && (MinItems is not > 0 || a.MinItems >= MinItems)
            && (MaxItems is null || a.MaxItems <= MaxItems);
    }

    private protected override void CollectValue(JsonElement value, string path, List<string> problems)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            problems.Add(Problem(path, "must be an array"));
            return;
        }

        var count = value.GetArrayLength();

        if (count < MinItems)
        {
            problems.Add(Problem(path, $"must have at least {MinItems} items"));
        }

        if (count > MaxItems)
        {
            problems.Add(Problem(path, $"must have at most {MaxItems} items"));
        }

        var index = 0;
        foreach (var item in value.EnumerateArray())
        {
            Items.Collect(item, $"{path}[{index}]", problems);
            index++;
        }
    }
}
