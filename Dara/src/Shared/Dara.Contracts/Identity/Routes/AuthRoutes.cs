namespace Dara.Contracts.Identity.Routes;

// sign-in, without a session except for logout; a template is the part of an address under the prefix
public static class AuthRoutes
{
    public const string Prefix = "/auth";

    // the panel: login and password, answered with the session cookie
    public const string AccountLoginTemplate = "/account/login";
    public const string AccountLogin = Prefix + AccountLoginTemplate;

    // a new client: the registration code from the panel, answered with tokens
    public const string ClientRegisterTemplate = "/client/register";
    public const string ClientRegister = Prefix + ClientRegisterTemplate;

    // an existing client: the login code from the panel, answered with tokens
    public const string ClientLoginTemplate = "/client/login";
    public const string ClientLogin = Prefix + ClientLoginTemplate;

    public const string RefreshTemplate = "/refresh";
    public const string Refresh = Prefix + RefreshTemplate;

    public const string LogoutTemplate = "/logout";
    public const string Logout = Prefix + LogoutTemplate;
}
