namespace Dara.Contracts.Identity.Routes;

// the account of the caller
public static class AccountRoutes
{
    public const string Prefix = "/account";

    public const string Account = Prefix;

    public const string EmailTemplate = "/email";
    public const string Email = Prefix + EmailTemplate;

    public const string PasswordTemplate = "/password";
    public const string Password = Prefix + PasswordTemplate;

    // a token for the forms of the panel with a file, json requests need none
    public const string AntiforgeryTemplate = "/antiforgery";
    public const string Antiforgery = Prefix + AntiforgeryTemplate;
}
