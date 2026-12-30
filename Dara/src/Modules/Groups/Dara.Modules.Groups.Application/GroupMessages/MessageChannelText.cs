using Dara.Modules.Groups.Domain.GroupMessages;

namespace Dara.Modules.Groups.Application.GroupMessages;

// commands, queries and dtos carry a channel as the name of its value
internal static class MessageChannelText
{
    // exactly the names, not the numbers of the enum
    public static MessageChannel Parse(string channel)
    {
        foreach (var known in Enum.GetValues<MessageChannel>())
        {
            if (known.ToString() == channel)
                return known;
        }

        throw new UnknownMessageChannelException(channel, string.Join(" or ", Enum.GetNames<MessageChannel>()));
    }
}
