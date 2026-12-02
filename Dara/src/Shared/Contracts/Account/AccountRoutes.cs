namespace Dara.Shared.Contracts.Account;

public static class AccountRoutes
{
    // a token for the forms of the panel (the upload of a plugin package, TASK-ENG-031); json endpoints need none
    public const string Antiforgery = "/account/antiforgery";

    // the account of the panel cookie: GET reads it, the changes need the current password
    public const string Account = "/account";
    public const string Email = Account + "/email";
    public const string Password = Account + "/password";
}
