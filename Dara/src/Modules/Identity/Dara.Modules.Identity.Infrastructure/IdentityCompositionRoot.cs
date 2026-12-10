using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Application.UserSessions.Authentication;
using Dara.Modules.Identity.Domain.Clients.Events;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Infrastructure.AccessControl;
using Dara.Modules.Identity.Infrastructure.Codes;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.UserSessions;
using Dara.Modules.Identity.Infrastructure.Users;
using Dara.Modules.Identity.Infrastructure.Users.Passwords;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Identity.Infrastructure;

public class IdentityCompositionRoot : ModuleCompositionRootBase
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

    // the domain events know nothing about relations, only this map does; a revoked client loses every relation it is in
    protected override void ConfigureRelationFacts(RelationFactsConfigurationBuilder builder)
    {
        builder.On<ClientRegisteredDomainEvent>(e => e.IsMain
            ? [
                RelationFact.Add(IdentityResources.Client.Ref(e.ClientId), IdentityRelations.Account, IdentityResources.User.Ref(e.UserId)),
                RelationFact.Add(IdentityResources.User.Ref(e.UserId), IdentityRelations.MainPanel, IdentityResources.Client.Ref(e.ClientId))
            ]
            : [
                RelationFact.Add(IdentityResources.Client.Ref(e.ClientId), IdentityRelations.Account, IdentityResources.User.Ref(e.UserId)),
                RelationFact.Add(IdentityResources.User.Ref(e.UserId), IdentityRelations.AuthorizedClient, IdentityResources.Client.Ref(e.ClientId)),
                RelationFact.Add(IdentityResources.Client.Ref(e.ClientId), IdentityRelations.ControlledBy, IdentityResources.User.Ref(e.UserId))
            ]);

        builder.On<ClientRevokedDomainEvent>(e => [RelationFact.RemoveObject(IdentityResources.Client.Ref(e.ClientId))]);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_options ?? ModuleSection.Get<IdentityOptions>() ?? new IdentityOptions());
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddSingleton<IClientCodeFactory, ClientCodeFactory>();
        services.AddScoped<IUserUniquenessChecker, UserUniquenessChecker>();
        services.AddScoped<CredentialsVerifier>();
        services.AddScoped<PanelSignInAuthenticator>();
    }
}