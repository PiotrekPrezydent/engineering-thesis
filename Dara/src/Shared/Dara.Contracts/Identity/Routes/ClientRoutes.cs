using Dara.Contracts.Http;

namespace Dara.Contracts.Identity.Routes;

// the clients of the account of the caller
public static class ClientRoutes
{
    public const string Prefix = "/clients";

    public static string Clients(bool includeRevoked = false) =>
        QueryString.Append(Prefix, ("includeRevoked", includeRevoked ? "true" : null));

    public const string MeTemplate = "/me";
    public const string Me = Prefix + MeTemplate;

    public const string ClientTemplate = "/{clientId:guid}";
    public static string Client(Guid clientId) => $"{Prefix}/{clientId}";

    public const string RevokeTemplate = ClientTemplate + "/revoke";
    public static string Revoke(Guid clientId) => $"{Client(clientId)}/revoke";

    // a code for a new client
    public const string RegistrationCodesTemplate = "/registration-codes";
    public const string RegistrationCodes = Prefix + RegistrationCodesTemplate;

    // a code for a new copy of the app of an existing client
    public const string LoginCodesTemplate = ClientTemplate + "/login-codes";
    public static string LoginCodes(Guid clientId) => $"{Client(clientId)}/login-codes";
}
