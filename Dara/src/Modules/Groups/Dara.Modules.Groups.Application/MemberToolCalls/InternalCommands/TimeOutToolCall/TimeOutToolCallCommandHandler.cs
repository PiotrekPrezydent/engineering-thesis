using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.TimeOutToolCall;

// a call that ended in the meantime stays as it is; the end of the call fails the step and the run
internal class TimeOutToolCallCommandHandler : ICommandHandler<TimeOutToolCallCommand>
{
    private readonly IMemberToolCallRepository _repository;
    private readonly TimeProvider _timeProvider;

    public TimeOutToolCallCommandHandler(IMemberToolCallRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(TimeOutToolCallCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        if (toolCall.IsWaiting)
            toolCall.TimeOut(_timeProvider.GetUtcNow().UtcDateTime);
    }
}
