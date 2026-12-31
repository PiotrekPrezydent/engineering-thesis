using System.Diagnostics.CodeAnalysis;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups.Events;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups;

// clients that talk to each other and to the agent the owner chose; messages and runs are aggregates of their own, the group
// only lets them start
public class Group : Entity, IAggregateRoot
{
    public GroupId Id { get; private set; }

    public string Name { get; private set; }

    // always one of the members
    public MemberId OwnerId { get; private set; }

    // a new list after every change, so events can keep the one they got
    public IReadOnlyList<MemberId> MemberIds { get; private set; }

    public JoinCode JoinCode { get; private set; }

    // a configuration of the owner, null for a group without an agent
    public AgentConfigurationId? AgentConfigurationId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    // soft delete, messages and runs still point at the group
    public DateTime? DeletedAt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private Group() { }
#pragma warning restore CS8618

    private Group(Member owner, string name, DateTime now)
    {
        CheckRule(new RevokedMemberCannotJoinRule(owner));

        Id = new GroupId(Guid.NewGuid());
        OwnerId = owner.Id;
        MemberIds = [owner.Id];
        JoinCode = JoinCode.New();
        CreatedAt = now;
        SetName(name);

        AddDomainEvent(new GroupCreatedDomainEvent(Id, OwnerId, Name));
    }

    public static Group Create(Member owner, string name, DateTime now)
    {
        return new Group(owner, name, now);
    }

    public void Join(Member member, string providedCode, DateTime now)
    {
        // the code goes first, without it the answer tells nothing about the group
        CheckRule(new ProvidedGroupJoiningCodeMustBeValidRule(JoinCode, providedCode, now));
        CheckRule(new RevokedMemberCannotJoinRule(member));
        CheckRule(new GroupMemberCannotBeAddedTwiceRule(MemberIds, member.Id));

        MemberIds = [.. MemberIds, member.Id];

        AddDomainEvent(new MemberJoinedGroupDomainEvent(Id, member.Id, MemberIds));
    }

    // the owner leaves only as the last member, the group goes with it
    public void Leave(MemberId memberId, DateTime now)
    {
        CheckRule(new NonActualMemberCannotLeaveGroupRule(MemberIds, memberId));
        CheckRule(new OwnerCannotLeaveNonEmptyGroupRule(OwnerId, MemberIds, memberId));

        if (memberId == OwnerId)
        {
            Delete(now);
            return;
        }

        MemberIds = MemberIds.Where(id => id != memberId).ToList();

        AddDomainEvent(new MemberLeftGroupDomainEvent(Id, memberId, MemberIds));
    }

    public void RemoveMember(MemberId editorId, MemberId memberId)
    {
        CheckRule(new OnlyGroupOwnerCanManageGroupRule(OwnerId, editorId));
        CheckRule(new OwnerCannotBeRemovedRule(OwnerId, memberId));
        CheckRule(new NonActualMemberCannotLeaveGroupRule(MemberIds, memberId));

        MemberIds = MemberIds.Where(id => id != memberId).ToList();

        AddDomainEvent(new MemberRemovedFromGroupDomainEvent(Id, memberId, MemberIds));
    }

    // the client of the owner was revoked, so the group goes to another client of the same account; the agent stays, its
    // configuration belongs to the account
    public void HandOver(MemberId revokedOwnerId, Member successor)
    {
        // a repeated command, or a group that has another owner already
        if (OwnerId != revokedOwnerId)
            return;

        CheckRule(new RevokedMemberCannotJoinRule(successor));

        if (!MemberIds.Contains(successor.Id))
        {
            MemberIds = [.. MemberIds, successor.Id];
            AddDomainEvent(new MemberJoinedGroupDomainEvent(Id, successor.Id, MemberIds));
        }

        OwnerId = successor.Id;

        AddDomainEvent(new GroupOwnerChangedDomainEvent(Id, revokedOwnerId, OwnerId, MemberIds));
    }

    // the old code stops working at once
    public void RegenerateJoinCode(MemberId editorId, DateTime? expiresAt, DateTime now)
    {
        CheckRule(new OnlyGroupOwnerCanManageGroupRule(OwnerId, editorId));
        var joinCode = JoinCode.New(expiresAt);
        CheckRule(new JoinCodeMustExpireInFutureRule(joinCode, now));

        JoinCode = joinCode;
    }

    public void Rename(MemberId editorId, string name)
    {
        CheckRule(new OnlyGroupOwnerCanManageGroupRule(OwnerId, editorId));

        var previousName = Name;
        SetName(name);

        if (Name != previousName)
            AddDomainEvent(new GroupRenamedDomainEvent(Id, MemberIds));
    }

    // the handler gives the agent owner behind the owner of the group, null when the account has no configuration at all;
    // without a configuration id the group has no agent
    public void ChooseAgent(MemberId editorId, AgentOwner? groupOwner, AgentConfigurationId? configurationId)
    {
        CheckRule(new OnlyGroupOwnerCanManageGroupRule(OwnerId, editorId));
        CheckRule(new AgentConfigurationMustBelongToGroupOwnerRule(groupOwner, configurationId));

        SetAgent(configurationId);
    }

    // the configuration was removed; a group that already chose another one stays as it is
    public void ClearAgent(AgentConfigurationId configurationId)
    {
        if (AgentConfigurationId == configurationId)
            SetAgent(null);
    }

    public void Delete(MemberId editorId, DateTime now)
    {
        CheckRule(new OnlyGroupOwnerCanManageGroupRule(OwnerId, editorId));

        Delete(now);
    }

    // a text in the agent channel is a prompt, the same command starts its run
    public GroupMessage SendMessage(Member author, MessageChannel channel, string text, DateTime now)
    {
        CheckRule(new OnlyActualGroupMemberCanSendMessageRule(MemberIds, author.Id));
        CheckRule(new AuthorMustNotBeRevokedRule(author));
        CheckRule(new MessageTextMustBeProvidedRule(text));
        CheckRule(new MessageTextMustNotBeTooLongRule(text));

        if (channel == MessageChannel.Agent)
            CheckRule(new AgentMustBeConfiguredRule(AgentConfigurationId));

        return GroupMessage.Create(new GroupMessageId(Guid.NewGuid()), Id, channel, new MemberAuthor(author.Id), new TextContent(text),
            MemberIds, now);
    }

    // a trace of something that already happened, its id is the id of the event, so a repeated command finds it; the author
    // may have left the group since then
    public GroupMessage RecordMessage(GroupMessageId messageId, MessageChannel channel, MessageAuthor author, MessageContent content,
        DateTime now)
    {
        return GroupMessage.Create(messageId, Id, channel, author, content, MemberIds, now);
    }

    // in the command that sent the prompt; the configuration comes from the agent owner behind the owner of the group, members
    // are the ones connected now with their tools; without any the agent still answers with text; planned runs are the ones of
    // the author in this group that still wait for the model
    public AgentRun StartAgentRun(GroupMessage message, Member author, AgentConfigurationSnapshot? configuration,
        IReadOnlyList<MemberSnapshot> members, int plannedRunsOfAuthor, DateTime now)
    {
        if (message.GroupId != Id || message.Channel != MessageChannel.Agent || message.Author != new MemberAuthor(author.Id))
            throw new ArgumentException($"Message {message.Id.Value} is not a prompt of the author in this group", nameof(message));

        CheckRule(new OnlyActualGroupMemberCanSendMessageRule(MemberIds, author.Id));
        CheckRule(new AuthorMustNotBeRevokedRule(author));
        CheckRule(new AgentMustBeConfiguredRule(configuration?.ConfigurationId));
        CheckRule(new AuthorMustNotHaveTooManyPlannedRunsRule(plannedRunsOfAuthor));

        if (configuration!.ConfigurationId != AgentConfigurationId)
            throw new ArgumentException("The configuration is not the one the group uses", nameof(configuration));

        // only members of the group can get steps of the plan, each is a participant once
        var participants = members
            .Where(m => MemberIds.Contains(m.MemberId) && m.Tools.Count > 0)
            .DistinctBy(m => m.MemberId)
            .ToList();

        return AgentRun.Start(Id, message.Id, author, configuration, new GroupSnapshot(Name, participants), now);
    }

    // runs in progress are stopped by their own commands
    private void Delete(DateTime now)
    {
        if (DeletedAt is not null)
            return;

        DeletedAt = now;

        AddDomainEvent(new GroupDeletedDomainEvent(Id, MemberIds));
    }

    private void SetAgent(AgentConfigurationId? configurationId)
    {
        if (AgentConfigurationId == configurationId)
            return;

        AgentConfigurationId = configurationId;

        AddDomainEvent(new GroupAgentChangedDomainEvent(Id, MemberIds));
    }

    [MemberNotNull(nameof(Name))]
    private void SetName(string name)
    {
        CheckRule(new GroupNameMustBeValidRule(name));

        Name = name.Trim();
    }
}
