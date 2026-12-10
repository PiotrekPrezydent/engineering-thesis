namespace Dara.Contracts.Groups.Requests;

// Channel is one of MessageChannels, a text in the channel Agent is a prompt
public record SendGroupMessageRequest(string Channel, string Text);
