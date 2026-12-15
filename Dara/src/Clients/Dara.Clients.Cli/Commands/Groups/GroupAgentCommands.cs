using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;

namespace Dara.Clients.Cli.Commands.Groups;

// the agent of a group: a configuration of the group owner or none. Api keys and configurations belong to the account and
// are made only in the panel
public sealed class GroupAgentCommands(ActingContext acting, GroupPrinter printer, ConsoleOutput output) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("group agent", "group agent <groupId>", "the agent of a group: its configuration, provider and model", ShowAsync),
        new("group agent set", "group agent set <groupId> <configurationId>",
            "chooses a configuration of the group owner as the agent of a group", SetAsync),
        new("group agent clear", "group agent clear <groupId>", "leaves a group without an agent", ClearAsync)
    ];

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();
        printer.PrintAgent(groupId, await acting.Api.Groups.GetAgentAsync(groupId, cancellationToken));
    }

    private async Task SetAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        var configurationId = arguments.RequiredGuid("configurationId");
        arguments.End();
        await acting.Api.Groups.ChooseAgentAsync(groupId, configurationId, cancellationToken);
        output.Line($"configuration {configurationId} is the agent of group {groupId}");
    }

    private async Task ClearAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();
        await acting.Api.Groups.ChooseAgentAsync(groupId, null, cancellationToken);
        output.Line($"group {groupId} has no agent now");
    }
}
