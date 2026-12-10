using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Identity.Application.AccessControl;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

public sealed class IdentityAccessSchema : IModuleAccessSchema
{
    public AccessSchema Schema { get; } = new AccessSchema.Builder()
        .HasResource(IdentityResources.User, user => user
            .HasRelation(IdentityRelations.MainPanel, mainPanel => mainPanel
                .AllowsSubject(IdentityResources.Client))
            .HasRelation(IdentityRelations.AuthorizedClient, authorizedClient => authorizedClient
                .AllowsSubject(IdentityResources.Client))
            .HasRelation(IdentityRelations.Manager, manager => manager
                .AllowsSubject(IdentityResources.Client))
            .HasPermission(IdentityPermissions.GetUser, p => p
                .Relation(IdentityRelations.MainPanel)
                .Relation(IdentityRelations.AuthorizedClient)
                .Relation(IdentityRelations.Manager))
            .HasPermission(IdentityPermissions.ManageUser, p => p
                .Relation(IdentityRelations.MainPanel)
                .Relation(IdentityRelations.Manager))
            .HasPermission(IdentityPermissions.ChangeUserEmail, p => p
                .Permission(IdentityPermissions.ManageUser))
            .HasPermission(IdentityPermissions.ChangeUserPassword, p => p
                .Permission(IdentityPermissions.ManageUser))
            .HasPermission(IdentityPermissions.CreateClientRegistrationCode, p => p
                .Permission(IdentityPermissions.ManageUser))
            // a manager never makes another manager
            .HasPermission(IdentityPermissions.GrantUserManager, p => p
                .Relation(IdentityRelations.MainPanel)))
        .HasResource(IdentityResources.Client, client => client
            .HasRelation(IdentityRelations.Account, account => account
                .AllowsSubject(IdentityResources.User))
            .HasRelation(IdentityRelations.ControlledBy, controlledBy => controlledBy
                .AllowsSubject(IdentityResources.User))
            .HasPermission(IdentityPermissions.ActAsClient, p => p
                .Self()
                .Through(IdentityRelations.ControlledBy, IdentityPermissions.ManageUser))
            .HasPermission(IdentityPermissions.GetClient, p => p
                .Self()
                .Through(IdentityRelations.Account, IdentityPermissions.GetUser))
            .HasPermission(IdentityPermissions.RenameClient, p => p
                .Permission(IdentityPermissions.ActAsClient))
            .HasPermission(IdentityPermissions.RevokeClient, p => p
                .Permission(IdentityPermissions.ActAsClient))
            .HasPermission(IdentityPermissions.CreateClientLoginCode, p => p
                .Permission(IdentityPermissions.ActAsClient)))
        .Build();
}
