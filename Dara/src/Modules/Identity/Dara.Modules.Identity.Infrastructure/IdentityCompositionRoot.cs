using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.SignIn;
using Dara.Modules.Identity.Application.AuthenticatePanelSignIn;
using Dara.Modules.Identity.Domain.Clients.Events;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.UserSessions;
using Dara.Modules.Identity.Infrastructure.Users;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Identity.Infrastructure;

public class IdentityCompositionRoot : ModuleCompositionRootBase
{
    private readonly IdentityOptions _options;

    public IdentityCompositionRoot() : this(new IdentityOptions())
    {
    }

    // tests give short lifetimes (refresh token, codes, panel sign-in) to check the expiry
    public IdentityCompositionRoot(IdentityOptions options)
    {
        _options = options;
    }

    protected override void ConfigureReferences(ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder builder)
    {
        builder
            .WithApplicationAssembly(IIdentityModule.ContainingAssembly)
            .WithInfrastructureAssembly(IdentityModule.ContainingAssembly)
            .WithDeclaredModuleInterface(IIdentityModule.AsTypeKey)
            .WithCompositionRoot(this);
    }

    protected override void ConfigureDataAccess(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder)
    {
        AddStandardDataAccess<IdentityContext>(builder);
    }

    protected override void ConfigureMediation(ModuleMediationConfiguration.ModuleMediationConfigurationBuilder builder)
    {
        AddStandardMediation(builder);
    }

    protected override void ConfigureProcessing(ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder builder)
    {
        AddStandardProcessing(builder);
    }

    protected override void ConfigureMessaging(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder)
    {
        AddStandardMessaging<IdentityContext>(builder);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_options);
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddSingleton<IClientCodeFactory, ClientCodeFactory>();
        services.AddScoped<IUserUniquenessChecker, UserUniquenessChecker>();
        services.AddScoped<CredentialsVerifier>();
        services.AddScoped<PanelSignInAuthenticator>();
    }

    // the account and its clients (ADR-0035, point 13): the panel changes what the account may change, every client
    // of the account acts for it and reads what it reads, the panel controls every client of the account; a client
    // is the caller and acts as itself
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<UserResource, UserRelation, UserPermission>(user =>
        {
            user.Relation(UserRelation.MainPanel).From<ClientResource>().Direct()
                .Grants(UserPermission.ManageClients, UserPermission.ManageAccess)
                .Includes(UserRelation.AuthorizedClient)
                .Manages(UserRelation.MainPanel, UserRelation.AuthorizedClient)
                .EstablishedOn<PanelClientCreatedDomainEvent>(e => (e.UserId.Value, e.ClientId.Value));

            user.Relation(UserRelation.AuthorizedClient).From<ClientResource>().Direct()
                .Grants(UserPermission.Read)
                .EstablishedOn<PanelClientCreatedDomainEvent>(e => (e.UserId.Value, e.ClientId.Value))
                .EstablishedOn<UserClientRegisteredDomainEvent>(e => (e.UserId.Value, e.ClientId.Value));
        });

        options.AddResourcePolicy<ClientResource, ClientRelation, ClientPermission>(client =>
        {
            client.IsCaller();
            client.Relation(ClientRelation.Actor).HeldBySelf();

            client.Relation(ClientRelation.Owner).Through(UserRelation.MainPanel)
                .Grants(ClientPermission.Read, ClientPermission.ManageAccess)
                .Includes(ClientRelation.Actor)
                .Manages(ClientRelation.Owner, ClientRelation.Actor)
                .EstablishedOn<PanelClientCreatedDomainEvent>(e => (e.ClientId.Value, e.UserId.Value))
                .EstablishedOn<UserClientRegisteredDomainEvent>(e => (e.ClientId.Value, e.UserId.Value));

            // a revoked client is gone for good: its tuples and additional roles, on it and as a subject, disappear
            client.RemovedOn<UserClientRevokedDomainEvent>(e => e.ClientId.Value);
        });
    }
}
