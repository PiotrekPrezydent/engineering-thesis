using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Application.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;

// the same rules as a result: only the executor and only once
internal class RejectToolCallCommandHandler : ICommandHandler<RejectToolCallCommand>
{
    private readonly IMemberToolCallRepository _repository;
    private readonly IReadModel _readModel;
    private readonly TimeProvider _timeProvider;

    public RejectToolCallCommandHandler(IMemberToolCallRepository repository, IReadModel readModel, TimeProvider timeProvider)
    {
        _repository = repository;
        _readModel = readModel;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RejectToolCallCommand command)
    {
        var toolCall = await _repository.GetByIdAsync(new MemberToolCallId(command.ToolCallId));
        var memberIds = await _readModel.FindActiveMemberIdsAsync(toolCall.GroupId);
        toolCall.Reject(new MemberId(command.ExecutorId), memberIds ?? [], command.Reason, _timeProvider.GetUtcNow().UtcDateTime);
    }
}
