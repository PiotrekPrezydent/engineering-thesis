using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Groups;

// the groups of the caller and their members: create, rename, delete, join with a code, leave, remove a member and a new
// join code
public sealed class GroupCommands(DaraClient client, ConsolePrompt prompt, GroupPrinter printer, ConsoleOutput output)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("groups", "groups", "the groups this client is a member of", ListAsync),
        new("group create", "group create <name>", "a new group owned by this client; the name may have spaces", CreateAsync),
        new("group show", "group show <groupId>", "one group with its members", ShowAsync),
        new("group rename", "group rename <groupId> <name>", "renames a group; the name may have spaces", RenameAsync),
        new("group delete", "group delete <groupId> [--yes]", "closes a group to every member for good; the server keeps its messages and agent runs", DeleteAsync),
        new("group join", "group join <groupId> <joinCode>", "joins a group with the code of its owner", JoinAsync),
        new("group leave", "group leave <groupId> [--yes]", "leaves a group; the owner leaves only as the last member and that deletes the group", LeaveAsync),
        new("group kick", "group kick <groupId> <memberId>", "removes a member from a group; it can come back until group join-code replaces the code", KickAsync),
        new("group join-code", "group join-code <groupId> [--expires-at \"yyyy-MM-dd HH:mm\"]",
            "a new join code, which replaces the old one; without --expires-at it does not expire", JoinCodeAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintGroups((await client.Api.Groups.ListAsync(cancellationToken)).Items);
    }

    private async Task CreateAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var name = arguments.Rest("name");
        printer.PrintCreated(name, await client.Api.Groups.CreateAsync(name, cancellationToken));
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();
        printer.PrintGroup(await client.Api.Groups.GetAsync(groupId, cancellationToken));
    }

    private async Task RenameAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        var name = arguments.Rest("name");
        await client.Api.Groups.RenameAsync(groupId, name, cancellationToken);
        output.Line($"group {groupId} renamed to {name}");
    }

    private async Task DeleteAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var yes = arguments.Flag("yes");
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();
        if (!await prompt.ConfirmAsync($"delete group {groupId}", yes, cancellationToken))
            return;

        await client.Api.Groups.DeleteAsync(groupId, cancellationToken);
        output.Line($"group {groupId} deleted");
    }

    private async Task JoinAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        var joinCode = arguments.RequiredText("joinCode");
        arguments.End();
        await client.Api.Groups.JoinAsync(groupId, joinCode, cancellationToken);
        output.Line($"joined group {groupId}: group show {groupId}");
    }

    private async Task LeaveAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var yes = arguments.Flag("yes");
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();

        // with its last member the group is gone
        var group = await client.Api.Groups.GetAsync(groupId, cancellationToken);
        var isLast = group.Members.Count == 1;
        if (isLast && !await prompt.ConfirmAsync($"leave group {groupId} and delete it, nobody else is in it", yes, cancellationToken))
            return;

        await client.Api.Groups.LeaveAsync(groupId, cancellationToken);
        output.Line(isLast ? $"left group {groupId}, which is deleted" : $"left group {groupId}");
    }

    private async Task KickAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var groupId = arguments.RequiredGuid("groupId");
        var memberId = arguments.RequiredGuid("memberId");
        arguments.End();
        await client.Api.Groups.RemoveMemberAsync(groupId, memberId, cancellationToken);
        output.Lines(
        [
            $"member {memberId} removed from group {groupId}",
            $"  it knows the join code: group join-code {groupId} makes a new one and keeps it out"
        ]);
    }

    private async Task JoinCodeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var expiresAt = arguments.TimeOption("expires-at");
        var groupId = arguments.RequiredGuid("groupId");
        arguments.End();
        printer.PrintJoinCode(groupId, await client.Api.Groups.RegenerateJoinCodeAsync(groupId, expiresAt, cancellationToken));
    }
}
