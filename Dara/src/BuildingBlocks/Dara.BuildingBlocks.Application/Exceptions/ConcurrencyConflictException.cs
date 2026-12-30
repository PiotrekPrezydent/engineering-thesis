namespace Dara.BuildingBlocks.Application.Exceptions;

// another command changed the same aggregate in the meantime; the http host answers 409, queues try again
public class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(Exception innerException)
        : base("The data was changed by another operation in the meantime", innerException)
    {
    }
}
