namespace Dara.Clients.Sdk.Events;

// everything the client wants its user to know, in one stream for a console or a UI: the connection, the session, the
// signals of the hub, the plugins and the tool calls it runs; a UI switches on the type, each type is in its own file
public abstract record DaraClientEvent;
