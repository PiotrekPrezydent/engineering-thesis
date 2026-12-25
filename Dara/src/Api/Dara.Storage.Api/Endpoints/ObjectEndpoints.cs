using System.Security.Cryptography;
using Dara.Storage.Api.Configuration;
using Dara.Storage.Api.Files;
using Dara.Storage.Api.Problems;

namespace Dara.Storage.Api.Endpoints;

// the list of a bucket and one object: GET /{bucket}, then PUT, GET, HEAD and DELETE /{bucket}/{key}
public static class ObjectEndpoints
{
    private const string ObjectTemplate = "/{bucket}/{**key}";

    public static IEndpointRouteBuilder MapObjectEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/{bucket}", ListAsync);
        app.MapPut(ObjectTemplate, PutAsync);
        app.MapMethods(ObjectTemplate, [HttpMethods.Get, HttpMethods.Head], GetAsync);
        app.MapDelete(ObjectTemplate, Delete);

        return app;
    }

    // [{"fileKey":"...","hash":"..."}], with the plugins of the build in the plugins bucket
    private static async Task<IResult> ListAsync(string bucket, ObjectStore store, BuildPluginFiles buildPlugins, CancellationToken cancellationToken)
    {
        if (!ObjectNames.IsSafeBucket(bucket))
            return StorageProblems.InvalidName("Invalid bucket");

        var files = new List<StoredFile>();
        foreach (var (key, path) in store.List(bucket).Concat(buildPlugins.List(bucket)))
        {
            // a file removed while the list is read is left out
            try
            {
                await using var stream = File.OpenRead(path);
                files.Add(new StoredFile(key, Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken))));
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
            }
        }

        return Results.Ok(files);
    }

    private static async Task<IResult> PutAsync(string bucket, string key, HttpContext context, ObjectStore store, BuildPluginFiles buildPlugins,
        StorageOptions options)
    {
        var path = buildPlugins.Contains(bucket, key) ? null : store.FindPath(bucket, key);
        if (path is null)
            return InvalidKey();

        if (context.Request.ContentLength > options.MaxObjectBytes)
            return StorageProblems.TooLarge();

        var hash = await store.SaveAsync(path, context.Request.Body, context.RequestAborted);
        if (hash is null)
            return StorageProblems.TooLarge();

        context.Response.Headers.ETag = Quote(hash);
        return Results.Ok();
    }

    private static async Task<IResult> GetAsync(string bucket, string key, HttpContext context, ObjectStore store, BuildPluginFiles buildPlugins)
    {
        var isBuildKey = buildPlugins.Contains(bucket, key);
        var path = isBuildKey ? buildPlugins.FindPath(key) : store.FindPath(bucket, key);
        if (path is null && !isBuildKey)
            return InvalidKey();

        // a build file that is not there is a missing object, like any other key
        if (!File.Exists(path))
            return HttpMethods.IsHead(context.Request.Method) ? Results.NotFound() : StorageProblems.NoSuchKey();

        // the etag is hashed from the file, simple and always matches the bytes served
        string etag;
        long length;
        try
        {
            await using var stream = File.OpenRead(path);
            length = stream.Length;
            etag = Quote(await SHA256.HashDataAsync(stream, context.RequestAborted));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Results.NotFound();
        }

        context.Response.Headers.ETag = etag;
        context.Response.ContentType = "application/octet-stream";
        context.Response.ContentLength = length;

        if (HttpMethods.IsGet(context.Request.Method))
            await context.Response.SendFileAsync(path, context.RequestAborted);

        return Results.Empty;
    }

    // 204 also when there is no such object
    private static IResult Delete(string bucket, string key, ObjectStore store, BuildPluginFiles buildPlugins)
    {
        var path = buildPlugins.Contains(bucket, key) ? null : store.FindPath(bucket, key);
        if (path is null)
            return InvalidKey();

        store.Delete(path);
        return Results.NoContent();
    }

    private static IResult InvalidKey()
    {
        return StorageProblems.InvalidName("Invalid bucket or key");
    }

    private static string Quote(byte[] hash)
    {
        return $"\"{Convert.ToHexStringLower(hash)}\"";
    }
}
