using Dara.Clients.Web.Live;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Web.Components;

// a page or a part of it that shows data of the server: it reads them again over http on the signals of the hub and
// after every connection, and its subscriptions end with it
public abstract class LiveComponent : ComponentBase, IDisposable
{
    private readonly List<Action> releases = [];

    [Inject] protected PanelHub Hub { get; set; } = default!;
    [Inject] protected PanelHubEvents Events { get; set; } = default!;
    [Inject] protected ILogger<LiveComponent> Logger { get; set; } = default!;

    protected void On<T>(Action<T> handler) => OnDispose(Events.On(handler));

    // the signals sent while the hub was away are lost, so every connection reads the state again
    protected void OnConnected(Action handler)
    {
        Hub.Resynced += handler;
        OnDispose(() => Hub.Resynced -= handler);
    }

    protected void OnDispose(Action release) => releases.Add(release);

    protected void Reload(Func<Task> load) => _ = ReloadAsync(load);

    private async Task ReloadAsync(Func<Task> load)
    {
        try
        {
            await InvokeAsync(async () =>
            {
                await load();
                StateHasChanged();
            });
        }
        catch (Exception e)
        {
            Logger.LogWarning("{Component} could not read its state again: {Message}", GetType().Name, e.Message);
        }
    }

    public virtual void Dispose() => releases.ForEach(release => release());
}
