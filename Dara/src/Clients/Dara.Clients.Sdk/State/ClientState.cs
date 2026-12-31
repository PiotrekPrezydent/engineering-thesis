namespace Dara.Clients.Sdk.State;

// what outlives a restart of the client: who it is, the refresh token of its session and the server that gave it (none in
// a state of an older client); every refresh gives a new refresh token, so the state is saved after each one
public sealed record ClientState(Guid UserId, Guid ClientId, string RefreshToken, Uri? ServerUrl = null);
