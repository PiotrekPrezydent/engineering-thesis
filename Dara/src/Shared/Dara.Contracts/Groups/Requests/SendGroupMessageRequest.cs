namespace Dara.Contracts.Groups.Requests;

// Channel is one of MessageChannels, a text in the channel Agent is a prompt; its length is in GroupMessageLimits
public record SendGroupMessageRequest(string Channel, string Text);
