namespace Dara.Storage.Api.Problems;

// the refusals of the server, each with its own title
public static class StorageProblems
{
    public static IResult InvalidName(string detail)
    {
        return Of(StatusCodes.Status400BadRequest, "InvalidName", detail);
    }

    public static IResult NoSuchKey()
    {
        return Of(StatusCodes.Status404NotFound, "NoSuchKey", "The object does not exist");
    }

    public static IResult TooLarge()
    {
        return Of(StatusCodes.Status413PayloadTooLarge, "EntityTooLarge", "The object is too large");
    }

    private static IResult Of(int status, string title, string detail)
    {
        return Results.Problem(detail, statusCode: status, title: title);
    }
}
