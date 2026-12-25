using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients.Commands.IssueClientLoginCode;
using Dara.Modules.Identity.Application.Clients.Commands.RegisterClient;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.UserSessions.Commands.SignInAccount;
using Dara.Modules.Identity.Application.UserSessions.Commands.SignInClient;
using Dara.Modules.Identity.Application.Users.Commands.CreateClientRegistrationCode;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Modules.Identity.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Identity.IntegrationTests;

// the identity module alone with its outbox loop
public class IdentityModuleHost : IAsyncDisposable
{
    public const string Password = "test-password-1";

    // the tests make many accounts, the real number only slows them down
    private const int PasswordHashIterations = 1000;

    private readonly IReadOnlyList<IHostedService> _workers;

    // no connection string: the module keeps its state in memory
    private static readonly IConfiguration Configuration = new ConfigurationBuilder().Build();

    public InMemoryEventBus EventBus { get; } = new();

    public IdentityCompositionRoot Root { get; }

    private IdentityModuleHost(IdentityOptions options)
    {
        Root = new IdentityCompositionRoot(options);

        Root.Initialize(Configuration, EventBus, AuthorizationCompositionRoot.GetBuilder());

        // the outbox, inbox and internal commands workers of the module, started and stopped by this host
        using (var scope = Root.CreateScope())
            _workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
    }

    public static async Task<IdentityModuleHost> StartAsync(CancellationToken cancellationToken, IdentityOptions? options = null)
    {
        var host = new IdentityModuleHost((options ?? new IdentityOptions()) with { PasswordHashIterations = PasswordHashIterations });
        foreach (var worker in host._workers)
            await worker.StartAsync(cancellationToken);

        return host;
    }

    // every call has its own scope, like a call of the api
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = Root.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IIdentityModule>().ExecuteCommandAsync(command);
    }

    public async Task<TResult> ExecuteAsync<TCommand, TResult>(TCommand command) where TCommand : ICommand<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IIdentityModule>().ExecuteCommandAsync<TCommand, TResult>(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IIdentityModule>().ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // the user id of a valid sign-in of the panel
    public async Task<Guid?> AuthenticateAsync(Guid panelSignInId)
    {
        await using var scope = Root.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IIdentityModule>().AuthenticatePanelSignInAsync(panelSignInId))?.UserId;
    }

    // reads module state that the module api has no query for
    public async Task<TResult> ReadAsync<TResult>(Func<IReadModel, TResult> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return read(scope.ServiceProvider.GetRequiredService<IReadModel>());
    }

    public Task<Guid> RegisterAsync(string login)
    {
        return ExecuteAsync<RegisterUserCommand, Guid>(new RegisterUserCommand(login, $"{login}@test.local", Password));
    }

    public Task<ClientCodeResult> CreateRegistrationCodeAsync(Guid userId)
    {
        return ExecuteAsync<CreateClientRegistrationCodeCommand, ClientCodeResult>(new CreateClientRegistrationCodeCommand(userId));
    }

    public Task<ClientTokensResult> RegisterClientWithCodeAsync(string code, string? type = "Pc", string? name = null, string kind = "PluginHost")
    {
        return ExecuteAsync<RegisterClientCommand, ClientTokensResult>(new RegisterClientCommand(code, kind, type, name));
    }

    // the panel creates a registration code and the app of the client registers itself with it
    public async Task<ClientTokensResult> RegisterClientAsync(Guid userId, string? type = "Pc", string? name = null, string kind = "PluginHost")
    {
        var code = await CreateRegistrationCodeAsync(userId);
        Assert.True(code.Succeeded, $"registration code: {code.Error}");
        var tokens = await RegisterClientWithCodeAsync(code.Code!, type, name, kind);
        Assert.True(tokens.Succeeded, $"registration: {tokens.Error}");
        return tokens;
    }

    public Task<ClientCodeResult> IssueLoginCodeAsync(Guid userId, Guid clientId)
    {
        return ExecuteAsync<IssueClientLoginCodeCommand, ClientCodeResult>(new IssueClientLoginCodeCommand(userId, clientId));
    }

    public Task<ClientTokensResult> SignInWithCodeAsync(string code)
    {
        return ExecuteAsync<SignInClientCommand, ClientTokensResult>(new SignInClientCommand(code));
    }

    // the panel issues a login code and an existing client signs in with it
    public async Task<ClientTokensResult> SignInClientAsync(Guid userId, Guid clientId)
    {
        var code = await IssueLoginCodeAsync(userId, clientId);
        Assert.True(code.Succeeded, $"login code: {code.Error}");
        return await SignInWithCodeAsync(code.Code!);
    }

    public Task<AccountSignInResult> SignInAccountAsync(string login, string password = Password)
    {
        return ExecuteAsync<SignInAccountCommand, AccountSignInResult>(new SignInAccountCommand(login, password));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await Root.DisposeAsync();
    }
}
