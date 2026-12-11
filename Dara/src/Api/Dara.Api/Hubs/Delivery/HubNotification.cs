using Dara.Contracts.Hub;

namespace Dara.Api.Hubs.Delivery;

// one notification to the connections of some groups (names of HubGroups): one call of a method of the client with
// a notification of Dara.Contracts
public sealed record HubNotification : HubDelivery
{
    public IReadOnlyList<string> Groups { get; }
    public Func<IAppHubClient, Task> Send { get; }

    public HubNotification(string name, IEnumerable<string> groups, Func<IAppHubClient, Task> send) : base(name)
    {
        Groups = groups.Distinct().ToList();
        Send = send;
    }

    public override Task DeliverAsync(HubDeliveryContext context)
    {
        if (Groups.Count == 0)
            return Task.CompletedTask;

        return Send(context.Hub.Clients.Groups(Groups));
    }
}
