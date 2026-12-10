namespace Dara.Contracts.Identity.Routes;

// the accounts the caller may see, its own included
public static class UserRoutes
{
    public const string Prefix = "/users";

    public const string Users = Prefix;

    public const string UserTemplate = "/{userId:guid}";
    public static string User(Guid userId) => $"{Prefix}/{userId}";
}
