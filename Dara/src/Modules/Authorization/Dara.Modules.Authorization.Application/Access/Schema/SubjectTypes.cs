using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.Access.Schema;

// a kind of subject as one text, the same in the tuples, in the stored schema and in the api: user or group#member
public static class SubjectTypes
{
    private const char SetSeparator = '#';

    public static IReadOnlyList<string> AllowedBy(RelationSchema relation)
    {
        return
        [
            .. relation.AllowedSubjects.Select(s => Of(s, null)),
            .. relation.AllowedSubjectSets.Select(s => Of(s.Resource, s.Relation))
        ];
    }

    public static string Of(Resource resource, Relation? relation) =>
        relation is null ? resource.Name : $"{SetPrefix(resource.Name)}{relation.Name}";

    // the relation is null for a subject that is the object itself
    public static (Resource Resource, Relation? Relation) Parse(string subjectType)
    {
        var separator = subjectType.IndexOf(SetSeparator);
        return separator < 0
            ? (new Resource(subjectType), null)
            : (new Resource(subjectType[..separator]), new Relation(subjectType[(separator + 1)..]));
    }

    // what every set of the resource starts with
    public static string SetPrefix(string resource) => $"{resource}{SetSeparator}";
}
