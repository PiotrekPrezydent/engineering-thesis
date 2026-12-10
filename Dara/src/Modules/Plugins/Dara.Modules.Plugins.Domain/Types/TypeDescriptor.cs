using System.Text.Json;

namespace Dara.Modules.Plugins.Domain.Types;

// one json schema node of a parameter or result; the subtype is the json type, constraints come from the .dll
public abstract record TypeDescriptor : IValueObject
{
    // the hierarchy is closed, every json type has its record in this folder
    private protected TypeDescriptor() { }

    public bool IsNullable { get; init; }

    // every value valid for the other type is valid here, used for results passed on
    public abstract bool Accepts(TypeDescriptor other);

    // problems of one json value, empty when the value is valid
    public IReadOnlyList<string> Validate(JsonElement value)
    {
        var problems = new List<string>();
        Collect(value, "", problems);
        return problems;
    }

    // "is not valid json" when the text does not parse
    public IReadOnlyList<string> Validate(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return ["is not valid json"];
        }

        using (document)
        {
            return Validate(document.RootElement);
        }
    }

    // a problem inside the value starts with its path, like "home.zip: " or "[2]: "
    internal void Collect(JsonElement value, string path, List<string> problems)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            if (!IsNullable)
            {
                problems.Add(Problem(path, "cannot be null"));
            }

            return;
        }

        CollectValue(value, path, problems);
    }

    // problems of a value that is not null
    private protected abstract void CollectValue(JsonElement value, string path, List<string> problems);

    private protected static string Problem(string path, string message)
    {
        return path.Length == 0 ? message : $"{path}: {message}";
    }

    // a type with null does not fit a type without it
    private protected bool NullFits(TypeDescriptor other)
    {
        return IsNullable || !other.IsNullable;
    }
}
