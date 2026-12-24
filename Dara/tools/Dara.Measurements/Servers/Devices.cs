using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.State;
using Dara.Measurements.Common;

namespace Dara.Measurements.Servers;

// clients of the account that owns everything on the measured server, each registered with a code of the panel like a
// real device
public sealed class Devices : IAsyncDisposable
{
    private readonly ServerStack _stack;
    private readonly List<DaraClient> _clients = [];

    private Devices(ServerStack stack, Panel panel)
    {
        _stack = stack;
        Panel = panel;
    }

    public Panel Panel { get; }

    public static async Task<Devices> SignInAsync(ServerStack stack, CancellationToken cancellationToken)
    {
        var panel = new Panel(stack.Url);
        await panel.SignInAsync(ServerStack.AdminLogin, stack.AdminPassword, cancellationToken);
        return new Devices(stack, panel);
    }

    public async Task<DaraClient> AddAsync(string name, string kind, string appType, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(_stack.WorkFolder, "clients", $"{Guid.NewGuid():N}");
        var client = new DaraClient(new DaraClientOptions(_stack.Url, folder) { Kind = kind, AppType = appType, Name = name }, stateStore: new MemoryState());
        _clients.Add(client);
        var result = await client.RegisterAsync(await Panel.RegistrationCodeAsync(cancellationToken), cancellationToken);
        if (!result.Succeeded)
            throw new InvalidOperationException($"{name} was not registered: {result.Error}");
        if (!client.IsConnected)
            throw new InvalidOperationException($"{name} did not connect to the hub");

        return client;
    }

    // a group of the first client, the others join it with its code
    public static async Task<Guid> GroupAsync(string name, IReadOnlyList<DaraClient> members, CancellationToken cancellationToken)
    {
        var group = await WhenKnownAsync(() => members[0].Api.Groups.CreateAsync(name, cancellationToken), cancellationToken);
        foreach (var member in members.Skip(1))
            await WhenKnownAsync(async () =>
            {
                await member.Api.Groups.JoinAsync(group.GroupId, group.JoinCode, cancellationToken);
                return true;
            }, cancellationToken);

        return group.GroupId;
    }

    public async ValueTask DisposeAsync()
    {
        await Task.WhenAll(_clients.Select(c => c.DisposeAsync().AsTask()));
        Panel.Dispose();
    }

    // the module of the groups hears about a new client a moment after its registration
    private static async Task<T> WhenKnownAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            try
            {
                return await action();
            }
            catch (DaraApiException e) when ((int)e.StatusCode == 409 && DateTime.UtcNow < end)
            {
                await Task.Delay(200, cancellationToken);
            }
        }
    }

    // the clients live as long as one session of the program, so their tokens stay out of the files
    private sealed class MemoryState : IClientStateStore
    {
        private ClientState? _state;

        public Task<ClientState?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(_state);

        public Task SaveAsync(ClientState state, CancellationToken cancellationToken = default)
        {
            _state = state;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            _state = null;
            return Task.CompletedTask;
        }
    }
}
