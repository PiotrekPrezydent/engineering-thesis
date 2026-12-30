using Dara.Modules.Groups.Application.Ports;

namespace Dara.Modules.Groups.AgentRunTests.Hosting;

// the hub of the host in these tests: every client of a scenario is connected, so the snapshot of a run has all of them
public sealed class ConnectedClients : IClientConnections
{
    public bool IsConnected(Guid clientId) => true;
}
