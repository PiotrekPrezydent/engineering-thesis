namespace Dara.Clients.Sdk.Events.Session;

// the session is over: a refused refresh (its code, e.g. refresh_revoked after the client was revoked) or a sign-out
// (no code); the client needs a new code from the account panel
public sealed record SessionEnded(string? Code, string Reason) : DaraClientEvent;
