using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Http;

namespace Dara.Clients.Web.Components.Groups;

// the messages of one channel, oldest first, put together from the pages of the server: the newest page is read again
// after every signal, the older ones one after another
public sealed class MessagePages
{
    public IReadOnlyList<GroupMessageResponse> Messages { get; private set; } = [];

    // reads the page before the first message; null at the beginning of the channel
    public string? OlderCursor { get; private set; }

    // a page with nothing in common with the list (a long break of the connection) replaces it, so no gap stays between them
    public void AddNewest(ListResponse<GroupMessageResponse> page)
    {
        var known = Messages.Select(m => m.MessageId).ToHashSet();
        var isApart = page.Items.All(m => !known.Contains(m.MessageId));
        if (known.Count == 0 || (isApart && page.NextCursor is not null))
        {
            Messages = Ordered(page.Items);
            OlderCursor = page.NextCursor;
        }
        else
        {
            // a message read again may have changed
            var read = page.Items.Select(m => m.MessageId).ToHashSet();
            Messages = Ordered(Messages.Where(m => !read.Contains(m.MessageId)).Concat(page.Items));
        }
    }

    // the page read with this cursor; a list replaced meanwhile has another one and the page does not belong to it
    public void AddOlder(string cursor, ListResponse<GroupMessageResponse> page)
    {
        if (cursor != OlderCursor)
            return;

        var known = Messages.Select(m => m.MessageId).ToHashSet();
        Messages = Ordered(page.Items.Where(m => !known.Contains(m.MessageId)).Concat(Messages));
        OlderCursor = page.NextCursor;
    }

    private static List<GroupMessageResponse> Ordered(IEnumerable<GroupMessageResponse> items) => [.. items.OrderBy(m => m.SentAt)];
}
