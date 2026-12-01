using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Application.Groups.EditEndpoint;

public class EditEndpointCommandHandler : ICommandHandler<EditEndpointCommand>
{
    private readonly IGroupRepository _repository;

    public EditEndpointCommandHandler(IGroupRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(EditEndpointCommand command)
    {
        var group = await _repository.GetByIdAsync(new GroupId(command.GroupId));
        group.EditEndpoint(new ParticipantId(command.RequesterId), ToUri(command.Endpoint));
    }

    // a text that is no address at all becomes a relative one, so the rule of the group gives the reason
    private static Uri? ToUri(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return null;

        return Uri.TryCreate(endpoint.Trim(), UriKind.RelativeOrAbsolute, out var uri) ? uri : new Uri("invalid", UriKind.Relative);
    }
}
