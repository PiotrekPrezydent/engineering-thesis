using System.Text.Json;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.GroupMessages.Events;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Groups.Events;
using Dara.Modules.Groups.Domain.Groups.Rules;
using static Dara.Modules.Groups.UnitTests.GroupsSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Groups.UnitTests.Groups;

public class GroupTests
{
    private readonly SampleClient _owner = Client("Owner");
    private readonly SampleClient _member = Client("Member");
    private readonly AgentOwner _agentOwner;

    public GroupTests()
    {
        _agentOwner = AgentOwner.Create(_owner.Member.UserId!);
    }

    private AgentConfiguration AddConfiguration(Uri? endpoint = null)
        => _agentOwner.AddConfiguration("local", "openai", "llama", null, endpoint, null);

    [Fact]
    public void NewGroupHasItsNameItsOwnerAsMemberAndNoAgent()
    {
        var group = Group.Create(_owner.Member, " Home ", Now);

        Assert.Equal("Home", group.Name);
        Assert.Equal(_owner.Id, group.OwnerId);
        Assert.Equal([_owner.Id], group.MemberIds);
        Assert.Equal(8, group.JoinCode.Value.Length);
        Assert.Null(group.JoinCode.ExpiresAt);
        Assert.Null(group.AgentConfigurationId);
        Assert.Equal("Home", Assert.IsType<GroupCreatedDomainEvent>(Assert.Single(group.DomainEvents)).Name);
    }

    public static TheoryData<string?> WrongNames => [(string?)null, "", "   ", "two\nlines", new string('a', 101)];

    [Theory]
    [MemberData(nameof(WrongNames))]
    public void GroupWithoutAProperNameIsRefusedAndTheOldNameStays(string? name)
    {
        AssertBroken<GroupNameMustBeValidRule>(() => Group.Create(_owner.Member, name!, Now));

        var group = GroupOf(_owner);

        AssertBroken<GroupNameMustBeValidRule>(() => group.Rename(_owner.Id, name!));
        Assert.Equal("Home", group.Name);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void NameOfOneToOneHundredCharactersIsKept(int length)
    {
        var group = GroupOf(_owner);

        // spaces around the name are not a part of it
        group.Rename(_owner.Id, $"  {new string('a', length)}  ");

        Assert.Equal(new string('a', length), group.Name);
    }

    [Fact]
    public void NewNameIsAnEventForEveryMemberAndTheSameNameIsNone()
    {
        var group = GroupOf(_owner, _member);
        group.ClearDomainEvents();

        group.Rename(_owner.Id, " Home ");
        Assert.Empty(group.DomainEvents);

        group.Rename(_owner.Id, "Garden");
        Assert.Equal([_owner.Id, _member.Id], Assert.IsType<GroupRenamedDomainEvent>(Assert.Single(group.DomainEvents)).MemberIds);
    }

    [Fact]
    public void RevokedClientFoundsNoGroup()
    {
        _owner.Member.MarkRevoked(_member.Id);

        AssertBroken<RevokedMemberCannotJoinRule>(() => Group.Create(_owner.Member, "Home", Now));
    }

    [Fact]
    public void MemberWhoIsNotTheOwnerChangesNothing()
    {
        var group = GroupOf(_owner, _member);
        var other = Client("Tablet");
        group.Join(other.Member, group.JoinCode.Value, Now);
        var code = group.JoinCode;
        group.ClearDomainEvents();

        AssertBroken<OnlyGroupOwnerCanManageGroupRule>(() => group.Rename(_member.Id, "Mine"));
        AssertBroken<OnlyGroupOwnerCanManageGroupRule>(() => group.RemoveMember(_member.Id, other.Id));
        AssertBroken<OnlyGroupOwnerCanManageGroupRule>(() => group.RegenerateJoinCode(_member.Id, null, Now));
        AssertBroken<OnlyGroupOwnerCanManageGroupRule>(() => group.Delete(_member.Id, Now));

        Assert.Equal(("Home", code, (DateTime?)null), (group.Name, group.JoinCode, group.DeletedAt));
        Assert.Equal([_owner.Id, _member.Id, other.Id], group.MemberIds);
        Assert.Empty(group.DomainEvents);
    }

    [Fact]
    public void PreviousOwnerLosesTheGroupWithTheHandOver()
    {
        var group = GroupOf(_owner, _member);

        group.HandOver(_owner.Id, _member.Member);

        AssertBroken<OnlyGroupOwnerCanManageGroupRule>(() => group.Delete(_owner.Id, Now));
        group.Rename(_member.Id, "Taken over");
        Assert.Equal("Taken over", group.Name);
    }

    // the account of a revoked owner must not lose its group
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GroupOfARevokedOwnerGoesToItsSuccessor(bool successorIsInTheGroup)
    {
        var successor = Client("Panel");
        var group = successorIsInTheGroup ? GroupOf(_owner, _member, successor) : GroupOf(_owner, _member);
        group.ClearDomainEvents();

        group.HandOver(_owner.Id, successor.Member);
        // the command may come twice
        group.HandOver(_owner.Id, successor.Member);

        Assert.Equal(successor.Id, group.OwnerId);
        Assert.Equal([_owner.Id, _member.Id, successor.Id], group.MemberIds);
        Assert.Equal(successorIsInTheGroup ? 0 : 1, group.DomainEvents.OfType<MemberJoinedGroupDomainEvent>().Count());
        var changed = Assert.Single(group.DomainEvents.OfType<GroupOwnerChangedDomainEvent>());
        Assert.Equal((_owner.Id, successor.Id), (changed.PreviousOwnerId, changed.OwnerId));
        Assert.Equal([_owner.Id, _member.Id, successor.Id], changed.MemberIds);
    }

    [Fact]
    public void MemberJoinsOnceAndLeavesOnce()
    {
        var group = GroupOf(_owner, _member);

        Assert.Equal([_owner.Id, _member.Id], group.MemberIds);
        var joined = Assert.IsType<MemberJoinedGroupDomainEvent>(group.DomainEvents.Last());
        Assert.Equal(_member.Id, joined.MemberId);
        Assert.Equal([_owner.Id, _member.Id], joined.MemberIds);
        AssertBroken<GroupMemberCannotBeAddedTwiceRule>(() => group.Join(_member.Member, group.JoinCode.Value, Now));

        group.Leave(_member.Id, Now);

        Assert.Equal([_owner.Id], group.MemberIds);
        Assert.Equal([_owner.Id], Assert.IsType<MemberLeftGroupDomainEvent>(group.DomainEvents.Last()).MemberIds);
        AssertBroken<NonActualMemberCannotLeaveGroupRule>(() => group.Leave(_member.Id, Now));
    }

    [Fact]
    public void OwnerLeavesOnlyAsTheLastMemberAndTheGroupGoesWithIt()
    {
        var group = GroupOf(_owner, _member);

        AssertBroken<OwnerCannotLeaveNonEmptyGroupRule>(() => group.Leave(_owner.Id, Now));

        group.Leave(_member.Id, Now);
        group.Leave(_owner.Id, Now.AddMinutes(1));

        Assert.Equal((Now, Now.AddMinutes(1)), (group.CreatedAt, group.DeletedAt!.Value));
        Assert.IsType<GroupDeletedDomainEvent>(group.DomainEvents.Last());
    }

    [Fact]
    public void DeletedGroupKeepsItsFirstEnd()
    {
        var group = GroupOf(_owner);

        group.Delete(_owner.Id, Now.AddMinutes(1));
        group.Delete(_owner.Id, Now.AddMinutes(2));

        Assert.Equal(Now.AddMinutes(1), group.DeletedAt);
        Assert.Single(group.DomainEvents.OfType<GroupDeletedDomainEvent>());
    }

    [Fact]
    public void ReplacedCodeStopsWorkingAtOnce()
    {
        var group = GroupOf(_owner);
        var oldCode = group.JoinCode.Value;

        group.RegenerateJoinCode(_owner.Id, null, Now);

        AssertBroken<ProvidedGroupJoiningCodeMustBeValidRule>(() => group.Join(_member.Member, oldCode, Now));
        group.Join(_member.Member, group.JoinCode.Value, Now);
        Assert.Contains(_member.Id, group.MemberIds);
    }

    [Fact]
    public void CodeWorksUntilItsLastMomentAndNotWhenItExpires()
    {
        var group = GroupOf(_owner);
        var expiresAt = Now.AddHours(1);
        group.RegenerateJoinCode(_owner.Id, expiresAt, Now);
        var late = Client("Late phone");

        group.Join(_member.Member, group.JoinCode.Value, expiresAt.AddTicks(-1));

        AssertBroken<ProvidedGroupJoiningCodeMustBeValidRule>(() => group.Join(late.Member, group.JoinCode.Value, expiresAt));
        Assert.Equal([_owner.Id, _member.Id], group.MemberIds);
    }

    [Fact]
    public void CodeWithoutADateNeverExpires()
    {
        var group = GroupOf(_owner);

        group.Join(_member.Member, group.JoinCode.Value, DateTime.MaxValue);

        Assert.Contains(_member.Id, group.MemberIds);
    }

    [Fact]
    public void NewCodeMustWorkAtLeastForAMoment()
    {
        var group = GroupOf(_owner);
        var oldCode = group.JoinCode;

        AssertBroken<JoinCodeMustExpireInFutureRule>(() => group.RegenerateJoinCode(_owner.Id, Now.AddTicks(-1), Now));
        AssertBroken<JoinCodeMustExpireInFutureRule>(() => group.RegenerateJoinCode(_owner.Id, Now, Now));
        Assert.Equal(oldCode, group.JoinCode);

        group.RegenerateJoinCode(_owner.Id, Now.AddTicks(1), Now);
        Assert.Equal(Now.AddTicks(1), group.JoinCode.ExpiresAt);
    }

    [Fact]
    public void OwnerChoosesAndClearsTheAgent()
    {
        var group = GroupOf(_owner);
        var configuration = AddConfiguration();

        group.ChooseAgent(_owner.Id, _agentOwner, configuration.Id);
        Assert.Equal(configuration.Id, group.AgentConfigurationId);
        Assert.IsType<GroupAgentChangedDomainEvent>(group.DomainEvents.Last());

        // the group already uses another configuration
        group.ClearAgent(new AgentConfigurationId(Guid.NewGuid()));
        Assert.Equal(configuration.Id, group.AgentConfigurationId);

        group.ChooseAgent(_owner.Id, _agentOwner, null);
        Assert.Null(group.AgentConfigurationId);
    }

    [Fact]
    public void ChoosingTheSameAgentAgainIsNoChange()
    {
        var group = GroupOf(_owner);
        var configuration = AddConfiguration();
        group.ChooseAgent(_owner.Id, _agentOwner, configuration.Id);
        group.ClearDomainEvents();

        group.ChooseAgent(_owner.Id, _agentOwner, configuration.Id);

        Assert.Equal(configuration.Id, group.AgentConfigurationId);
        Assert.Empty(group.DomainEvents);
    }

    [Fact]
    public void OnlyOwnerChoosesTheAgentAndOnlyFromItsConfigurations()
    {
        var group = GroupOf(_owner, _member);
        var configuration = AddConfiguration();

        AssertBroken<OnlyGroupOwnerCanManageGroupRule>(() => group.ChooseAgent(_member.Id, _agentOwner, configuration.Id));
        AssertBroken<AgentConfigurationMustBelongToGroupOwnerRule>(() => group.ChooseAgent(_owner.Id, null, configuration.Id));
        AssertBroken<AgentConfigurationMustBelongToGroupOwnerRule>(() =>
            group.ChooseAgent(_owner.Id, _agentOwner, new AgentConfigurationId(Guid.NewGuid())));

        Assert.Null(group.AgentConfigurationId);
    }

    [Theory]
    [InlineData("http://localhost:11434/v1")]
    [InlineData("https://models.example.com:8443/api/")]
    public void EndpointIsAnAbsoluteHttpAddress(string endpoint)
    {
        Assert.Equal(new Uri(endpoint), AddConfiguration(new Uri(endpoint)).Endpoint);
    }

    [Fact]
    public void EndpointCanBeClearedForACloudProvider()
    {
        var configuration = AddConfiguration(new Uri("http://localhost:11434"));

        _agentOwner.ChangeConfiguration(configuration.Id, "cloud", "google", "gemini-2.5-flash", null, null, null);

        Assert.Null(configuration.Endpoint);
    }

    [Theory]
    [InlineData("/v1")]
    [InlineData("ftp://models.example.com")]
    [InlineData("file:///c:/models")]
    public void EndpointMustBeAnAbsoluteHttpOrHttpsAddress(string endpoint)
    {
        AssertBroken<EndpointMustBeAbsoluteHttpUriRule>(() => AddConfiguration(new Uri(endpoint, UriKind.RelativeOrAbsolute)));
        Assert.Empty(_agentOwner.Configurations);
    }

    [Fact]
    public void TextInTheAgentChannelIsAPromptAndNeedsAnAgent()
    {
        var group = GroupOf(_owner, _member);

        var chat = group.SendMessage(_member.Member, MessageChannel.Chat, "hello", Now);
        Assert.Equal(MessageChannel.Chat, chat.Channel);
        Assert.Equal(new MemberAuthor(_member.Id), chat.Author);
        Assert.Equal(new TextContent("hello"), chat.Content);
        Assert.Equal([_owner.Id, _member.Id], Assert.IsType<GroupMessageSentDomainEvent>(Assert.Single(chat.DomainEvents)).MemberIds);

        AssertBroken<AgentMustBeConfiguredRule>(() => group.SendMessage(_member.Member, MessageChannel.Agent, "turn on the light", Now));

        group.ChooseAgent(_owner.Id, _agentOwner, AddConfiguration().Id);
        var prompt = group.SendMessage(_member.Member, MessageChannel.Agent, "turn on the light", Now);

        Assert.Equal(MessageChannel.Agent, prompt.Channel);
    }

    [Fact]
    public void ApiKeyStaysOutOfTheSnapshot()
    {
        var apiKey = _agentOwner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "my key", "google", new EncryptedApiKey("secret-key"));
        var configuration = _agentOwner.AddConfiguration("cloud", "google", "gemini-2.5-flash", apiKey.Id, null, null);

        var snapshot = _agentOwner.TakeSnapshot(configuration.Id)!;

        Assert.Equal(apiKey.Id, snapshot.ApiKeyId);
        Assert.DoesNotContain("secret-key", JsonSerializer.Serialize(snapshot));
    }

    [Theory]
    [InlineData(MessageChannel.Chat)]
    [InlineData(MessageChannel.Agent)]
    public void StrangerCannotWriteToTheGroup(MessageChannel channel)
    {
        var group = GroupOf(_owner, _member);
        group.ChooseAgent(_owner.Id, _agentOwner, AddConfiguration().Id);

        AssertBroken<OnlyActualGroupMemberCanSendMessageRule>(() => group.SendMessage(Client("Stranger").Member, channel, "hello", Now));
    }
}
