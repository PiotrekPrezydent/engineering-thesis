using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Identity.Integration;

// the names of Identity other modules may use in their access policies: the account and the client, the caller of
// every request; a relation to a client needs nothing more, a caller stands for every client it may act as
public static class IdentityAccess
{
    public const string User = "identity.user";
    public const string Client = "identity.client";

    // every client of the account reads what the account reads
    public static readonly AccessPermission UserRead = new(User, "read");

    // the panel of the account changes what the account may change
    public static readonly AccessPermission UserManage = new(User, "manage");
}