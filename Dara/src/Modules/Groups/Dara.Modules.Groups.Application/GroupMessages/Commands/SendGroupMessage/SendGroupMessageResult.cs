namespace Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;

// the run only for a prompt, its plan comes later
public record SendGroupMessageResult(Guid MessageId, Guid? AgentRunId);
