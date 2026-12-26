using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;

// only the executor answers and only once; a result that does not fit the return type fails the call
public class ReportToolCallResultCommandHandler : ICommandHandler<ReportToolCallResultCommand>
{
    private readonly IMemberToolCallRepository _repository;
    private readonly TimeProvider _timeProvider;

    public ReportToolCallResultCommandHandler(IMemberToolCallRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ReportToolCallResultCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        toolCall.Complete(new MemberId(command.ExecutorId), command.Succeeded, command.ResultJson, command.Error,
            _timeProvider.GetUtcNow().UtcDateTime);
    }
}
