namespace Dara.Modules.Groups.Application.GroupMessages;

public class UnknownMessageChannelException : Exception
{
    public UnknownMessageChannelException(string channel, string known) : base($"'{channel}' is not a channel, use {known}") { }
}
