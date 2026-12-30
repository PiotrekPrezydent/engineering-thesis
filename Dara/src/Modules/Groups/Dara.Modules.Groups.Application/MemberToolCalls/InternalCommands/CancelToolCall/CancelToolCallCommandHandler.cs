using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.CancelToolCall;

// only a waiting call; the device may have started already, its late result gets a conflict
internal class CancelToolCallCommandHandler : ICommandHandler<CancelToolCallCommand>
{
    private readonly IMemberToolCallRepository _repository;
    private readonly TimeProvider _timeProvider;

    public CancelToolCallCommandHandler(IMemberToolCallRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(CancelToolCallCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        if (toolCall.IsWaiting)
            toolCall.Cancel(_timeProvider.GetUtcNow().UtcDateTime);
    }
}
