namespace Dara.Contracts.Errors;

// the "code" of a refused request that any area can answer with
public static class CommonErrorCodes
{
    // 400, the "rule" field names the rule and the detail explains it
    public const string RuleBroken = "rule_broken";
    // 400, the request does not have the shape of its contract: a missing or null field, broken json, a wrong type; the
    // detail names the field
    public const string InvalidRequest = "invalid_request";
    // 400, an id in the route is not a guid
    public const string InvalidObjectId = "invalid_object_id";
    // 400, an address (a file storage server, a model server) from a private network or of the server itself, which only the
    // operator of the server can allow in its configuration
    public const string AddressNotAllowed = "address_not_allowed";
    // 400, the session may not act for that client: not a guid, no such client, revoked, of another account or without the
    // right; the answer does not tell which
    public const string InvalidActAs = "invalid_act_as";
    // 400, a form of the panel without a valid antiforgery token
    public const string AntiforgeryInvalid = "antiforgery_invalid";
    // 403, the caller sees the resource but may not do this
    public const string Forbidden = "forbidden";
    // 403, a change sent with the panel cookie from outside the panel
    public const string CrossSiteRequest = "cross_site_request";
    // 404, no such resource, or one the caller may not know about
    public const string NotFound = "not_found";
    // 409, the state of the resource takes no such change
    public const string Conflict = "conflict";
    // 409, a parallel request took the same unique key first
    public const string AlreadyExists = "already_exists";
    // 409, the resource changed in the meantime, the client tries again
    public const string ConcurrencyConflict = "concurrency_conflict";
    // 429, too many attempts in a short time, Retry-After gives the seconds after which it surely works again
    public const string TooManyRequests = "too_many_requests";
}
