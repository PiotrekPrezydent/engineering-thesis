namespace Dara.BuildingBlocks.Integration.Authorization;

public static class EntityIds
{
    // the form of an id in tuples and checks: a guid in its "D" form, lower case
    public static string Of(Guid id) => id.ToString("D");
}
