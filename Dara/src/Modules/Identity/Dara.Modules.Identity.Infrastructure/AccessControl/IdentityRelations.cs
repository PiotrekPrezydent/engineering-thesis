using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

public static class IdentityRelations
{
    // clients of an account
    public static readonly Relation MainPanel = new("main_panel");
    public static readonly Relation AuthorizedClient = new("authorized_client");
    // given by hand through the api, so no domain event adds it
    public static readonly Relation Manager = new("manager");

    // the account of a client
    public static readonly Relation Account = new("account");
    // the same account, only for a client that is not the main one: nobody acts for the main client
    public static readonly Relation ControlledBy = new("controlled_by");
}
