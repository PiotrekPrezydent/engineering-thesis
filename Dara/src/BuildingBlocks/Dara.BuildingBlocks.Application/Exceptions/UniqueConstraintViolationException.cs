namespace Dara.BuildingBlocks.Application.Exceptions;

// a command lost a race for a unique value; the http host answers 409
public class UniqueConstraintViolationException : Exception
{
    // name of the violated index or constraint, null when the database did not say it
    public string? IndexName { get; }

    public UniqueConstraintViolationException(string? indexName, Exception innerException)
        : base($"Unique constraint {indexName ?? "(unknown)"} was violated", innerException)
    {
        IndexName = indexName;
    }
}
