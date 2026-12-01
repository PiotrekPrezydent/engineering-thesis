using System.Text.Json;

namespace Dara.Server.Modules.Orchestration.Domain.Types;

// a class or record, a dictionary when it has only additional properties; the reader does not give objects yet
public sealed record ObjectType(IReadOnlyList<PropertyDescription> Properties) : TypeDescription
{
    // type of values under any other key, keys are always text; without it other keys are not checked
    public TypeDescription? AdditionalProperties { get; init; }

    // every property here fits the same property there or, when it is missing, is optional; values of a type without
    // additional properties carry only its properties, so keys known only there must fit additional properties here
    public override bool Accepts(TypeDescription other)
    {
        return other is ObjectType o
            && NullFits(other)
            && Properties.All(p => AcceptsProperty(p, o))
            && o.Properties.Where(q => Find(q.Name) is null).All(q => AcceptsOtherKey(q.Type))
            && (o.AdditionalProperties is null || AcceptsOtherKey(o.AdditionalProperties));
    }

    public PropertyDescription? Find(string name)
    {
        return Properties.FirstOrDefault(p => p.Name == name);
    }

    private protected override void CollectValue(JsonElement value, string path, List<string> problems)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            problems.Add(Problem(path, "must be an object"));
            return;
        }

        foreach (var property in Properties)
        {
            var propertyPath = PropertyPath(path, property.Name);

            if (value.TryGetProperty(property.Name, out var item))
            {
                property.Type.Collect(item, propertyPath, problems);
            }
            else if (property.IsRequired)
            {
                problems.Add(Problem(propertyPath, "is required"));
            }
        }

        if (AdditionalProperties is null)
        {
            return;
        }

        foreach (var item in value.EnumerateObject().Where(i => Find(i.Name) is null))
        {
            AdditionalProperties.Collect(item.Value, PropertyPath(path, item.Name), problems);
        }
    }

    private static bool AcceptsProperty(PropertyDescription property, ObjectType other)
    {
        return other.Find(property.Name) is { } same
            ? property.Type.Accepts(same.Type) && (!property.IsRequired || same.IsRequired)
            : !property.IsRequired
              && (other.AdditionalProperties is null || property.Type.Accepts(other.AdditionalProperties));
    }

    private bool AcceptsOtherKey(TypeDescription type)
    {
        return AdditionalProperties is null || AdditionalProperties.Accepts(type);
    }

    private static string PropertyPath(string path, string name)
    {
        return path.Length == 0 ? name : $"{path}.{name}";
    }
}
