namespace Dara.Clients.Sdk.Events.Connection;

// Connected also means: refresh the views over http, the signals of the break are lost
public sealed record ConnectionChanged(DaraConnectionState State, string? Detail) : DaraClientEvent;
