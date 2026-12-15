using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api;

namespace Dara.Clients.Cli.Shell;

// the client chosen with as <clientId>: the http requests of the commands go with X-Act-As for it; the session, the hub
// and the local plugins always stay of this client. A sign-out or the end of the session clears it
public sealed class ActingContext(DaraClient client)
{
    private volatile DaraApi? _acting;

    public Guid? ClientId => _acting?.ActingClientId;

    // the api for the commands over http
    public DaraApi Api => _acting ?? client.Api;

    // the api of the other client, checked before it is kept
    public void Set(DaraApi acting)
    {
        _acting = acting;
    }

    public void Clear()
    {
        _acting = null;
    }
}
