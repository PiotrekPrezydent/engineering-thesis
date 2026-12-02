using Dara.Api.Common.Hubs;
using Dara.Api.Common.Notifications;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.Groups.GetGroupDetails;
using Dara.Modules.Groups.Integration;
using Dara.Contracts;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Api.Modules.Groups.Notifications;

public class NotifyGroupCreatedHandler : IHubNotificationHandler<NewGroupCreatedIntegrationEvent>
{ 
    private readonly IGroupsModule _groupModule;
    private readonly IHubContext<AppHub, IAppHubClient> _context;
    
    public NotifyGroupCreatedHandler(IGroupsModule groupModule, IHubContext<AppHub, IAppHubClient> context)
    {
        _groupModule = groupModule;
        _context = context;
    }

    public async Task HandleAsync(NewGroupCreatedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        var client = _context.Clients.Group(HubGroups.Client(notification.GroupOwnerId));
        var details = await _groupModule.ExecuteQueryAsync<GetGroupDetailsQuery,GroupDetailsDto>(new GetGroupDetailsQuery(notification.GroupId));
        
        await client.OnGroupCreated(new GroupCreatedNotification(details.GroupId, details.GroupName, details.JoinCode));
    }
}