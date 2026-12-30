using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.PanelSignIns.Authentication;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Infrastructure.Codes;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.Users;
using Dara.Modules.Identity.Infrastructure.Users.Passwords;
using Dara.Modules.Identity.Infrastructure.UserSessions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Dara.Modules.Identity.Application.AccessControl.IdentityAuth.Permissions;
using static Dara.Modules.Identity.Application.AccessControl.IdentityAuth.Relations;

namespace Dara.Modules.Identity.Infrastructure;

public class IdentityCompositionRoot : ModuleCompositionRootBase<IIdentityModule, IdentityModule, IdentityContext>
{
    private readonly IdentityOptions? _options;

    // the lifetimes come from Modules:Identity of the configuration
    public IdentityCompositionRoot()
    {
    }

    // tests give short lifetimes (refresh token, codes, panel sign-in) to check the expiry
    public IdentityCompositionRoot(IdentityOptions options)
    {
        _options = options;
    }

    public override string ModuleName => "Identity";

    protected override void ConfigureRelations(IRelationGraphBuilder graphBuilder)
    {
        graphBuilder.DefineResource(IdentityAuth.User)
            .AddRelation(MainPanel, IdentityAuth.Client)
            .AddRelation(AuthorizedClient, IdentityAuth.Client)
            .AddPermission(GetUser, p => p.AnyOf(p.Relation(MainPanel), p.Relation(AuthorizedClient)))
            .AddPermission(ManageUser, p => p.Relation(MainPanel))
            .AddPermission(ChangeUserEmail, p => p.Permission(ManageUser))
            .AddPermission(ChangeUserPassword, p => p.Permission(ManageUser))
            .AddPermission(CreateClientRegistrationCode, p => p.Permission(ManageUser));

        graphBuilder.DefineResource(IdentityAuth.Client)
            .AddRelation(ControlledBy, IdentityAuth.User)
            .AddPermission(GetClient, p => p.AnyOf(p.Self(), p.Traverse(ControlledBy, GetUser)))
            .AddPermission(ActAsClient, p => p.AnyOf(p.Self(), p.Traverse(ControlledBy, ManageUser)))
            .AddPermission(RenameClient, p => p.Traverse(ControlledBy, ManageUser))
            .AddPermission(RevokeClient, p => p.Traverse(ControlledBy, ManageUser))
            .AddPermission(CreateClientLoginCode, p => p.Traverse(ControlledBy, ManageUser));
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_options ?? ModuleSection.Get<IdentityOptions>() ?? new IdentityOptions());
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        // created now, so a wrong key stops the start of the module
        services.AddSingleton<IClientCodeFactory>(new ClientCodeFactory(ModuleSection.GetSection("ClientCodes").Get<ClientCodeOptions>() ?? new ClientCodeOptions()));
        services.AddSingleton<ExpiredClientCodesWorker>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<ExpiredClientCodesWorker>());
        services.AddScoped<IUserUniquenessChecker, UserUniquenessChecker>();
        services.AddScoped<CredentialsVerifier>();
        services.AddScoped<PanelSignInAuthenticator>();
    }
}
