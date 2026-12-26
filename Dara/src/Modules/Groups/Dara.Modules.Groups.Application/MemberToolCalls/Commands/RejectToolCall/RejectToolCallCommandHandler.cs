using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;

// the same rules as a result: only the executor and only once
public class RejectToolCallCommandHandler : ICommandHandler<RejectToolCallCommand>
{
    private readonly IMemberToolCallRepository _repository;
    private readonly TimeProvider _timeProvider;

    public RejectToolCallCommandHandler(IMemberToolCallRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RejectToolCallCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        toolCall.Reject(new MemberId(command.ExecutorId), command.Reason, _timeProvider.GetUtcNow().UtcDateTime);
    }
}
