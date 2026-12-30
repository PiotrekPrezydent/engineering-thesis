namespace Dara.Modules.Groups.Domain.MemberToolCalls;

// given together with the plan, so a step knows its call before the call exists
public record MemberToolCallId(Guid Value) : BaseEntityId(Value);
