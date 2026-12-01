namespace Dara.Clients.Core.State;

// the state of one instance; the file store keeps the refresh token as plain text (TASK-ENG-034-D04 A, a known limit),
// a desktop or mobile client can put a protected store behind this interface
public interface IClientStateStore
{
    // null when there is no state or it cannot be read
    Task<ClientState?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(ClientState state, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}
