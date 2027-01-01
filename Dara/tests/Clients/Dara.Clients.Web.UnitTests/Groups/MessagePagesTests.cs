using Dara.Clients.Web.Components.Groups;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Http;

namespace Dara.Clients.Web.UnitTests.Groups;

// the messages of a channel put together from pages that come in any order
public class MessagePagesTests
{
    private readonly MessagePages _pages = new();

    [Fact]
    public void NewestPageReadAgainAddsOnlyWhatIsNew()
    {
        _pages.AddNewest(Page("older", 3, 4));

        _pages.AddNewest(Page("another", 4, 5));

        Assert.Equal(["3", "4", "5"], Texts);
        Assert.Equal("older", _pages.OlderCursor);
    }

    [Fact]
    public void MessageReadAgainReplacesTheOldOne()
    {
        _pages.AddNewest(Page(null, 1, 2));
        var changed = Message(2) with { Content = new MessageContentResponse(MessageContentKinds.Text, "changed", null, null, null) };

        _pages.AddNewest(new ListResponse<GroupMessageResponse>([changed]));

        Assert.Equal(["1", "changed"], Texts);
    }

    [Fact]
    public void OlderPagesGoBeforeTheFirstMessageUntilTheBeginning()
    {
        _pages.AddNewest(Page("older", 3, 4));

        _pages.AddOlder("older", Page(null, 1, 2));

        Assert.Equal(["1", "2", "3", "4"], Texts);
        Assert.Null(_pages.OlderCursor);
    }

    // more messages than a page came while the connection was broken, so what is between is not known
    [Fact]
    public void PageFarFromTheListReplacesItAndALateOlderPageIsLeftOut()
    {
        _pages.AddNewest(Page("before 3", 3, 4));

        _pages.AddNewest(Page("before 8", 8, 9));
        _pages.AddOlder("before 3", Page(null, 1, 2));

        Assert.Equal(["8", "9"], Texts);
        Assert.Equal("before 8", _pages.OlderCursor);
    }

    private IEnumerable<string?> Texts => _pages.Messages.Select(m => m.Content.Text);

    // the server gives a page from its newest message
    private static ListResponse<GroupMessageResponse> Page(string? nextCursor, params int[] numbers) =>
        new(numbers.OrderDescending().Select(Message).ToList(), nextCursor);

    private static GroupMessageResponse Message(int number) => new(
        new Guid(number, 0, 0, new byte[8]), MessageChannels.Chat, new MessageAuthorResponse(MessageAuthorKinds.Member, Guid.NewGuid(), "Anna"),
        new MessageContentResponse(MessageContentKinds.Text, number.ToString(), null, null, null), DateTime.UnixEpoch.AddMinutes(number), null);
}
