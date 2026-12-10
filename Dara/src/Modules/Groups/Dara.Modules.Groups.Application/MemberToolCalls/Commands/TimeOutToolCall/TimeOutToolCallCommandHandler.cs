using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.TimeOutToolCall;

// a call that ended in the meantime stays as it is; the end of the call fails the step and the run
public class TimeOutToolCallCommandHandler : ICommandHandler<TimeOutToolCallCommand>
{
    private readonly IMemberToolCallRepository _repository;

    public TimeOutToolCallCommandHandler(IMemberToolCallRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(TimeOutToolCallCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        if (toolCall.IsWaiting)
            toolCall.TimeOut();
    }
}
