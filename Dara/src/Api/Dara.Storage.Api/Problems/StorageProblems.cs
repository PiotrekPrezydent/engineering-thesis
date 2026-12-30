namespace Dara.Storage.Api.Problems;

// the refusals of the server, each with its own title
public static class StorageProblems
{
    public static IResult BadRequest(int status, string detail)
    {
        return Of(status, "InvalidRequest", detail);
    }

    // does not tell a missing key from a wrong one
    public static IResult Unauthorized()
    {
        return Of(StatusCodes.Status401Unauthorized, "Unauthorized", "The header X-Api-Key needs a key of this server");
    }

    public static IResult InvalidName(string detail)
    {
        return Of(StatusCodes.Status400BadRequest, "InvalidName", detail);
    }

    public static IResult NoSuchKey()
    {
        return Of(StatusCodes.Status404NotFound, "NoSuchKey", "The object does not exist");
    }

    public static IResult KeyConflict()
    {
        return Of(StatusCodes.Status409Conflict, "KeyConflict", "One of two objects cannot be a folder of the other");
    }

    public static IResult ObjectInUse()
    {
        return Of(StatusCodes.Status409Conflict, "ObjectInUse", "Another program uses the file of the object, try again");
    }

    public static IResult TooLarge()
    {
        return Of(StatusCodes.Status413PayloadTooLarge, "EntityTooLarge", "The object is too large");
    }

    public static IResult Unavailable()
    {
        return Of(StatusCodes.Status503ServiceUnavailable, "StorageUnavailable", "The disk of the server refused the operation");
    }

    private static IResult Of(int status, string title, string detail)
    {
        return Results.Problem(detail, statusCode: status, title: title);
    }
}
