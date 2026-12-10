namespace Dara.Modules.Groups.Domain.MemberToolCalls;

public interface IMemberToolCallRepository : IRepository
{
    Task AddAsync(MemberToolCall toolCall);

    Task<MemberToolCall> GetByIdAsync(MemberToolCallId toolCallId);
}
