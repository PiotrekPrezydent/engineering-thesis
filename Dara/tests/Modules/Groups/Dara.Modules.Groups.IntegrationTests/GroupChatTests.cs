using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;
using Dara.Modules.Groups.Application.Members.InternalCommands.RenameMember;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Integration.GroupMessages;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// what a group keeps from its two channels and how a member reads it back
public class GroupChatTests
{
    private const int MaxTextLength = 4000;

    [Fact]
    public async Task MessagesComeBackNewestFirstWithTheirAuthors()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        var first = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "anyone home?");
        var second = await scenario.SendAsync(host, scenario.LaptopId, MessageChannel.Chat, "  me  ");
        var third = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "good");

        var messages = (await scenario.GetMessagesAsync(host, MessageChannel.Chat)).Items;
        Assert.Equal(
        [
            (third.MessageId, new MessageAuthorDto("Member", scenario.PhoneId, "Bob-Phone"), "good"),
            (second.MessageId, new MessageAuthorDto("Member", scenario.LaptopId, "Bob-Laptop"), "  me  "),
            (first.MessageId, new MessageAuthorDto("Member", scenario.PhoneId, "Bob-Phone"), "anyone home?")
        ], messages.Take(3).Select(m => (m.MessageId, m.Author, m.Content.Text!)));

        // before them only the news that the laptop joined
        var joined = Assert.Single(messages.Skip(3));
        Assert.Equal((new MessageAuthorDto("Member", scenario.LaptopId, "Bob-Laptop"), new MessageContentDto("MemberJoined", null, scenario.LaptopId, null, null)),
            (joined.Author, joined.Content));
    }

    // the list of members shows both with the start of their ids; one that wrote nothing counts too, and one that is gone
    [Fact]
    public async Task AuthorsOfOneNameAreToldApart()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.ExecuteAsync(new RenameMemberCommand(scenario.LaptopId, 1, "bob-phone"));
        var phone = $"Bob-Phone #{scenario.PhoneId.ToString("N")[..8]}";

        var sent = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "it is me");
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal([phone], await NamesAsync(1));
        Assert.Equal(phone, host.Published.Of<GroupMessageSentIntegrationEvent>().Single(e => e.MessageId == sent.MessageId).Author.Name);

        await scenario.SendAsync(host, scenario.LaptopId, MessageChannel.Chat, "no, me");
        await host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.LaptopId));
        await host.WaitForEmptyQueuesAsync();
        Assert.Equal(["Server", $"bob-phone #{scenario.LaptopId.ToString("N")[..8]}", phone], await NamesAsync(3));

        async Task<List<string>> NamesAsync(int count) =>
            (await scenario.GetMessagesAsync(host, MessageChannel.Chat, limit: count)).Items.Select(m => m.Author.Name).ToList();
    }

    // otherwise the laptop would look like the phone does next to another device of its name
    [Fact]
    public async Task NameThatEndsLikeAMarkGetsItsOwnMark()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var copied = $"Bob-Phone #{scenario.PhoneId.ToString("N")[..8]}";
        await host.ExecuteAsync(new RenameMemberCommand(scenario.LaptopId, 1, copied));

        await scenario.SendAsync(host, scenario.LaptopId, MessageChannel.Chat, "it is me");

        var message = (await scenario.GetMessagesAsync(host, MessageChannel.Chat, limit: 1)).Items[0];
        Assert.Equal($"{copied} #{scenario.LaptopId.ToString("N")[..8]}", message.Author.Name);
    }

    // a removed member did not write it, so the server is the author; the name stays readable after the member is gone
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChatTellsThatAMemberIsGone(bool removed)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        if (removed)
            await host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.LaptopId));
        else
            await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));
        await host.WaitForEmptyQueuesAsync();

        var newest = (await scenario.GetMessagesAsync(host, MessageChannel.Chat)).Items[0];
        Assert.Equal(removed
                ? (new MessageAuthorDto("Server", null, "Server"), new MessageContentDto("MemberRemoved", null, scenario.LaptopId, null, null))
                : (new MessageAuthorDto("Member", scenario.LaptopId, "Bob-Laptop"), new MessageContentDto("MemberLeft", null, scenario.LaptopId, null, null)),
            (newest.Author, newest.Content));
    }

    // the trace of an event is written later, by a command that may wait behind others
    [Fact]
    public async Task TraceStandsWhereItsEventHappened()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.StopWorkersAsync();

        await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));
        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "alone now");
        await host.StartWorkersAsync();
        await host.WaitForEmptyQueuesAsync();

        var messages = (await scenario.GetMessagesAsync(host, MessageChannel.Chat)).Items;
        Assert.Equal(["Text", "MemberLeft"], messages.Take(2).Select(m => m.Content.Kind));
    }

    [Fact]
    public async Task EachChannelKeepsItsOwnMessages()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("Hi Bob"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var chat = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "hello people");
        var prompt = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Agent, "hello agent");
        await host.WaitForEmptyQueuesAsync();

        // the answer of the model has the name of the model, the prompt leads to its run
        var agent = (await scenario.GetMessagesAsync(host, MessageChannel.Agent)).Items;
        Assert.Equal([("Agent", PlanningScenario.ModelName, "Hi Bob", null), ("Member", "Bob-Phone", "hello agent", prompt.AgentRunId)],
            agent.Select(m => (m.Author.Kind, m.Author.Name, m.Content.Text!, m.AgentRunId)));

        var people = (await scenario.GetMessagesAsync(host, MessageChannel.Chat)).Items;
        Assert.Equal(chat.MessageId, people[0].MessageId);
        Assert.All(people, m => Assert.Equal(("Chat", null), (m.Channel, m.AgentRunId)));

        var all = (await scenario.GetMessagesAsync(host)).Items;
        Assert.Equal(agent.Concat(people).Select(m => m.MessageId).Order(), all.Select(m => m.MessageId).Order());
    }

    [Fact]
    public async Task GroupShowsNothingFromAnotherGroup()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var other = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.PhoneId, "Garage"));

        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "only for Home");

        Assert.Empty((await PlanningScenario.GetMessagesAsync(host, other.GroupId)).Items);
    }

    [Theory]
    [InlineData(MessageChannel.Chat)]
    [InlineData(MessageChannel.Agent)]
    public async Task LongestTextIsKeptWholeAndALongerOneIsRefused(MessageChannel channel)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("ok"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var longest = new string('a', MaxTextLength);

        await AssertBrokenAsync<MessageTextMustNotBeTooLongRule>(() => scenario.SendAsync(host, scenario.PhoneId, channel, longest + "a"));
        await scenario.SendAsync(host, scenario.PhoneId, channel, longest);
        await host.WaitForEmptyQueuesAsync();

        var texts = (await scenario.GetMessagesAsync(host, channel)).Items.Where(m => m.Author.Kind == "Member").Select(m => m.Content.Text).OfType<string>();
        Assert.Equal([longest], texts);
    }

    [Fact]
    public async Task AnswerOfTheModelMayBeLongerThanAMessageOfAMember()
    {
        var answer = new string('b', 3 * MaxTextLength);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text(answer));
        var scenario = await PlanningScenario.CreateAsync(host);

        await scenario.StartRunAsync(host, "tell me a long story");
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal(answer, (await scenario.GetMessagesAsync(host, MessageChannel.Agent)).Items[0].Content.Text);
        Assert.Equal(AgentRunStatus.Completed, Assert.Single(await scenario.ReadRunsAsync(host)).Status);
    }

    [Fact]
    public async Task PagesGiveEveryMessageOnce()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        for (var i = 0; i < 5; i++)
            await scenario.SendAsync(host, i % 2 == 0 ? scenario.PhoneId : scenario.LaptopId, MessageChannel.Chat, $"message {i}");

        var pages = new List<GroupMessagesPage> { await scenario.GetMessagesAsync(host, limit: 2) };
        while (pages[^1].NextCursor is { } cursor)
            pages.Add(await scenario.GetMessagesAsync(host, cursor: cursor, limit: 2));

        // with the news about the laptop there are six, so the last page is full and still has no next one
        Assert.Equal([2, 2, 2], pages.Select(p => p.Items.Count));
        Assert.Equal(["message 4", "message 3", "message 2", "message 1", "message 0", null], pages.SelectMany(p => p.Items).Select(m => m.Content.Text));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("12_34_56")]
    [InlineData("99999999999999999999_00000000000000000000000000000001")]
    [InlineData("9000000000000000000_00000000000000000000000000000001")]
    [InlineData("638000000000000000_nonsense")]
    public async Task WrongCursorStartsFromTheNewest(string cursor)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "newest");

        Assert.Equal("newest", (await scenario.GetMessagesAsync(host, cursor: cursor)).Items[0].Content.Text);
    }

    // a queued command may run twice, and after the group is gone
    [Fact]
    public async Task RecordedMessageIsKeptOnceAndNotInADeletedGroup()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var record = new RecordGroupMessageCommand(Guid.NewGuid(), scenario.GroupId, MessageChannel.Agent, new ServerAuthor(), new TextContent("restarted"),
            DateTime.UtcNow);

        await host.ExecuteAsync(record);
        await host.ExecuteAsync(record);
        var message = Assert.Single((await scenario.GetMessagesAsync(host, MessageChannel.Agent)).Items);
        Assert.Equal((record.MessageId, new MessageAuthorDto("Server", null, "Server"), "restarted"), (message.MessageId, message.Author, message.Content.Text));

        await host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId));
        await host.ExecuteAsync(record with { MessageId = Guid.NewGuid() });
        Assert.Single((await scenario.GetMessagesAsync(host, MessageChannel.Agent)).Items);
    }
}
