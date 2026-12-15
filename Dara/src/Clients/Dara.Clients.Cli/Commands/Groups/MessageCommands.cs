using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Cli.Commands.Groups;

// the messages of a group: a plain message goes to the channel Chat, a prompt for the agent to the channel Agent and
// starts an agent run; the text needs no quotes
public sealed class MessageCommands(ActingContext acting, GroupPrinter printer, ConsoleOutput output) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("group send", "group send <groupId> <text>", "a message to the members of a group (channel Chat)", SendAsync)
        {
            Aliases = ["sm"]
        },
        new("group prompt", "group prompt <groupId> <text>",
            "a prompt for the agent of a group (channel Agent); it starts an agent run", PromptAsync),
        new("group messages", "group messages <groupId> [--channel chat|agent] [--cursor c] [--limit n]",
            "the messages of a group, the newest first; the cursor reads the older page", MessagesAsync)
    ];

    private async Task SendAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        var text = arguments.Rest("text");
        var sent = await acting.Api.Groups.SendMessageAsync(groupId, MessageChannels.Chat, text, cancellationToken);
        output.Line($"message {sent.MessageId} sent to group {groupId}");
    }

    private async Task PromptAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        var text = arguments.Rest("text");
        var sent = await acting.Api.Groups.SendMessageAsync(groupId, MessageChannels.Agent, text, cancellationToken);
        output.Line(sent.AgentRunId is { } agentRunId
            ? $"prompt sent, agent run {agentRunId}: run show {agentRunId}"
            : $"prompt {sent.MessageId} sent to group {groupId}");
    }

    private async Task MessagesAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var channel = Channel(arguments.Option("channel"));
        var cursor = arguments.Option("cursor");
        var limit = arguments.Int("limit");
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();
        var page = await acting.Api.Groups.GetMessagesAsync(groupId, channel, cursor, limit, cancellationToken);
        printer.PrintMessages(groupId, page.Items, page.NextCursor);
    }

    private static string? Channel(string? text)
    {
        return text?.ToLowerInvariant() switch
        {
            null => null,
            "chat" => MessageChannels.Chat,
            "agent" => MessageChannels.Agent,
            _ => throw new CommandUsageException($"--channel is chat or agent, not {text}")
        };
    }
}
