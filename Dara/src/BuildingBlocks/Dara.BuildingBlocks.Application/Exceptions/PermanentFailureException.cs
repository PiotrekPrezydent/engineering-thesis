namespace Dara.BuildingBlocks.Application.Exceptions;

// a queued message or command that no retry can fix; the queue parks it at once instead of trying again
public class PermanentFailureException : Exception
{
    public PermanentFailureException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}
