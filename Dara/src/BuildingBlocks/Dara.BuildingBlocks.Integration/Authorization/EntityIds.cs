namespace Dara.BuildingBlocks.Integration.Authorization;

public static class EntityIds
{
    // "*": in a tuple the subject "every entity of the subject type" (public access), in an additional role the object
    // "every entity of the type" (a global role, granted only by the seed); never a real id
    public const string All = "*";

    // the form of an id in tuples and checks: a guid in its "D" form, lower case
    public static string Of(Guid id) => id.ToString("D");
}
