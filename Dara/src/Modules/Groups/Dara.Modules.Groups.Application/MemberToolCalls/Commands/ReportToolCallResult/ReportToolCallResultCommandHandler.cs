using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Application.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;

// only the executor answers and only once; a result that does not fit the return type fails the call
internal class ReportToolCallResultCommandHandler : ICommandHandler<ReportToolCallResultCommand>
{
    private readonly IMemberToolCallRepository _repository;
    private readonly IReadModel _readModel;
    private readonly TimeProvider _timeProvider;

    public ReportToolCallResultCommandHandler(IMemberToolCallRepository repository, IReadModel readModel, TimeProvider timeProvider)
    {
        _repository = repository;
        _readModel = readModel;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ReportToolCallResultCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        var memberIds = await _readModel.FindActiveMemberIdsAsync(toolCall.GroupId);
        var executorId = new MemberId(command.ExecutorId);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (command.Succeeded)
            toolCall.Complete(executorId, memberIds ?? [], command.ResultJson, now);
        else
            toolCall.Fail(executorId, memberIds ?? [], command.Error, now);
    }
}
