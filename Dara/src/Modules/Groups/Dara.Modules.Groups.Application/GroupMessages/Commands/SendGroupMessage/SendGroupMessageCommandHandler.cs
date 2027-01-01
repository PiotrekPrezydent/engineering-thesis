using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Application.Members.Tools;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;

// a prompt and its run are saved in one transaction, so a broken rule of the run leaves no message either
internal class SendGroupMessageCommandHandler : ICommandHandler<SendGroupMessageCommand, SendGroupMessageResult>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;
    private readonly IAgentOwnerRepository _owners;
    private readonly IGroupMessageRepository _messages;
    private readonly IAgentRunRepository _runs;
    private readonly MemberToolsReader _toolsReader;
    private readonly IReadModel _readModel;
    private readonly TimeProvider _timeProvider;

    public SendGroupMessageCommandHandler(IGroupRepository groups, IMemberRepository members, IAgentOwnerRepository owners,
        IGroupMessageRepository messages, IAgentRunRepository runs, MemberToolsReader toolsReader, IReadModel readModel,
        TimeProvider timeProvider)
    {
        _groups = groups;
        _members = members;
        _owners = owners;
        _messages = messages;
        _runs = runs;
        _toolsReader = toolsReader;
        _readModel = readModel;
        _timeProvider = timeProvider;
    }

    public async Task<SendGroupMessageResult> HandleAsync(SendGroupMessageCommand command)
    {
        var channel = MessageChannelText.Parse(command.Channel);
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        var author = await _members.GetRegisteredAsync(new MemberId(command.AuthorId));

        var message = group.SendMessage(author, channel, command.Text, _timeProvider.GetUtcNow().UtcDateTime);
        await _messages.AddAsync(message);

        if (channel != MessageChannel.Agent)
            return new SendGroupMessageResult(message.Id.Value, null);

        var configuration = await FindConfigurationAsync(group);
        var members = await _toolsReader.ForRunAsync(group.MemberIds);
        var plannedRuns = await CountPlannedRunsAsync(group.Id, author.Id);
        var run = group.StartAgentRun(message, author, configuration, members, plannedRuns,
            _timeProvider.GetUtcNow().UtcDateTime);
        await _runs.AddAsync(run);

        return new SendGroupMessageResult(message.Id.Value, run.Id.Value);
    }

    // prompts sent at the same moment do not see each other and can pass the limit together, the limit of prompts per
    // minute still holds them
    private Task<int> CountPlannedRunsAsync(GroupId groupId, MemberId authorId)
    {
        return _readModel.Query<AgentRun>()
            .CountAsync(r => r.GroupId == groupId && r.AuthorId == authorId && r.Status == AgentRunStatus.PlanGenerating);
    }

    // the configuration of the account behind the owner of the group, null when the group has none or it is gone
    private async Task<AgentConfigurationSnapshot?> FindConfigurationAsync(Group group)
    {
        if (group.AgentConfigurationId is not { } configurationId)
            return null;

        var owner = await _members.GetByIdAsync(group.OwnerId);
        var agentOwner = owner.UserId is { } userId ? await _owners.FindByIdAsync(userId) : null;
        return agentOwner?.TakeSnapshot(configurationId);
    }
}
