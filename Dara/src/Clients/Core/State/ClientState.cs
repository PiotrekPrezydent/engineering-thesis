namespace Dara.Clients.Core.State;

// what outlives a restart of the client: who it is and the refresh token of its session; every refresh gives a new
// refresh token, so the state is saved after each one
public sealed record ClientState(Guid UserId, Guid ClientId, string RefreshToken);
