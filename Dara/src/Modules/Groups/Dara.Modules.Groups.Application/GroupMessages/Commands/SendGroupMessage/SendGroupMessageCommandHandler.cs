using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Application.Members.Tools;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;

// a prompt and its run are saved in one transaction, so a broken rule of the run leaves no message either; the run starts
// without connected devices too, the agent then answers with text; the model is called later from the outbox
public class SendGroupMessageCommandHandler : ICommandHandler<SendGroupMessageCommand, SendGroupMessageResult>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;
    private readonly IAgentOwnerRepository _owners;
    private readonly IGroupMessageRepository _messages;
    private readonly IAgentRunRepository _runs;
    private readonly MemberToolsReader _toolsReader;

    public SendGroupMessageCommandHandler(IGroupRepository groups, IMemberRepository members, IAgentOwnerRepository owners,
        IGroupMessageRepository messages, IAgentRunRepository runs, MemberToolsReader toolsReader)
    {
        _groups = groups;
        _members = members;
        _owners = owners;
        _messages = messages;
        _runs = runs;
        _toolsReader = toolsReader;
    }

    public async Task<SendGroupMessageResult> HandleAsync(SendGroupMessageCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        var author = await GetRegisteredAsync(new MemberId(command.AuthorId));

        var message = group.SendMessage(author, command.Channel, command.Text);
        await _messages.AddAsync(message);

        if (command.Channel != MessageChannel.Agent)
            return new SendGroupMessageResult(message.Id.Value, null);

        var configuration = await FindConfigurationAsync(group);
        var members = await _toolsReader.ForRunAsync(group.MemberIds);
        var run = group.StartAgentRun(message, author, configuration, members);
        await _runs.AddAsync(run);

        return new SendGroupMessageResult(message.Id.Value, run.Id.Value);
    }

    // the configuration of the account behind the owner of the group, null when the group has none or it is gone
    private async Task<AgentConfigurationSnapshot?> FindConfigurationAsync(Group group)
    {
        if (group.AgentConfigurationId is not { } configurationId)
            return null;

        var owner = await _members.GetByIdAsync(group.OwnerId);
        var agentOwner = await _owners.FindByIdAsync(owner.UserId);
        return agentOwner?.TakeSnapshot(configurationId);
    }

    // a client registered a moment ago may not be a member yet, the http command does not make a pending one
    private async Task<Member> GetRegisteredAsync(MemberId memberId)
    {
        Member member;
        try
        {
            member = await _members.GetByIdAsync(memberId);
        }
        catch (EntityNotFoundException)
        {
            throw new MemberNotYetRegisteredException(memberId.Value);
        }

        return member.IsRegistered ? member : throw new MemberNotYetRegisteredException(memberId.Value);
    }
}
