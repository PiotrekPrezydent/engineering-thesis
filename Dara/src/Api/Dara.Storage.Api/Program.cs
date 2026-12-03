using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Dara.Storage.Api;

// a small s3-like file server: objects are files of <root>/<bucket>/<key>, no signatures, one api key header
public class Program
{
    private const string ApiKeyHeader = "X-Api-Key";
    private static readonly Regex AllowedName = new("^[a-z0-9._/-]+$", RegexOptions.Compiled);

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var app = builder.Build();

        var section = app.Configuration.GetSection("Storage");
        var configuredRoot = section["Root"];
        var root = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredRoot) ? "storage" : configuredRoot, AppContext.BaseDirectory);
        var maxBytes = section.GetValue<long?>("MaxObjectBytes") ?? 10485760;
        var keys = (section.GetSection("ApiKeys").Get<string[]>() ?? [])
            .Where(key => !string.IsNullOrEmpty(key))
            .Select(Encoding.UTF8.GetBytes)
            .ToArray();

        // an empty list of keys refuses everything
        app.Use(async (context, next) =>
        {
            if (!IsAuthorized(context, keys))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            await next();
        });

        app.MapPut("/{bucket}/{**key}", async (string bucket, string key, HttpContext context) =>
        {
            var path = ResolvePath(root, bucket, key);
            if (path is null)
            {
                return Results.Problem("Invalid bucket or key", statusCode: StatusCodes.Status400BadRequest, title: "InvalidName");
            }

            if (context.Request.ContentLength > maxBytes)
            {
                return TooLarge();
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // written aside and moved, so a reader never sees half a file
            var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            string etag;
            try
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                long total = 0;
                await using (var file = File.Create(temporary))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await context.Request.Body.ReadAsync(buffer, context.RequestAborted)) > 0)
                    {
                        total += read;
                        if (total > maxBytes)
                        {
                            file.Close();
                            File.Delete(temporary);
                            return TooLarge();
                        }

                        hash.AppendData(buffer, 0, read);
                        await file.WriteAsync(buffer.AsMemory(0, read), context.RequestAborted);
                    }
                }

                etag = Quote(hash.GetHashAndReset());
                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }

            context.Response.Headers.ETag = etag;
            return Results.Ok();
        });

        app.MapMethods("/{bucket}/{**key}", ["GET", "HEAD"], async (string bucket, string key, HttpContext context) =>
        {
            var path = ResolvePath(root, bucket, key);
            if (path is null)
            {
                return Results.Problem("Invalid bucket or key", statusCode: StatusCodes.Status400BadRequest, title: "InvalidName");
            }

            if (!File.Exists(path))
            {
                return HttpMethods.IsHead(context.Request.Method)
                    ? Results.NotFound()
                    : Results.Problem("The object does not exist", statusCode: StatusCodes.Status404NotFound, title: "NoSuchKey");
            }

            // the etag is hashed from the file, simple and always matches the bytes served
            string etag;
            long length;
            try
            {
                await using var stream = File.OpenRead(path);
                length = stream.Length;
                etag = Quote(await SHA256.HashDataAsync(stream, context.RequestAborted));
            }
            catch (FileNotFoundException)
            {
                return Results.NotFound();
            }

            context.Response.Headers.ETag = etag;
            context.Response.ContentType = "application/octet-stream";
            context.Response.ContentLength = length;

            if (HttpMethods.IsHead(context.Request.Method))
            {
                return Results.Empty;
            }

            await context.Response.SendFileAsync(path, context.RequestAborted);
            return Results.Empty;
        });

        app.MapDelete("/{bucket}/{**key}", (string bucket, string key) =>
        {
            var path = ResolvePath(root, bucket, key);
            if (path is null)
            {
                return Results.Problem("Invalid bucket or key", statusCode: StatusCodes.Status400BadRequest, title: "InvalidName");
            }

            File.Delete(path);
            return Results.NoContent();
        });

        app.Run();
    }

    private static IResult TooLarge() =>
        Results.Problem("The object is too large", statusCode: StatusCodes.Status413PayloadTooLarge, title: "EntityTooLarge");

    private static string Quote(byte[] hash) => $"\"{Convert.ToHexStringLower(hash)}\"";

    private static bool IsAuthorized(HttpContext context, byte[][] keys)
    {
        var header = context.Request.Headers[ApiKeyHeader].ToString();
        if (header.Length == 0)
        {
            return false;
        }

        var given = Encoding.UTF8.GetBytes(header);
        var ok = false;

        // every key is compared, so the time does not tell which one matched
        foreach (var key in keys)
        {
            ok |= given.Length == key.Length && CryptographicOperations.FixedTimeEquals(given, key);
        }

        return ok;
    }

    // null when the names are not safe; the file always lies inside the root
    private static string? ResolvePath(string root, string bucket, string key)
    {
        if (string.IsNullOrEmpty(bucket) || string.IsNullOrEmpty(key) || bucket.Contains('/'))
        {
            return null;
        }

        var name = $"{bucket}/{key}";
        if (!AllowedName.IsMatch(name))
        {
            return null;
        }

        // empty segments also reject absolute paths and a trailing slash
        if (name.Split('/').Any(segment => segment.Length == 0 || segment is "." or ".."))
        {
            return null;
        }

        var rootFull = Path.GetFullPath(root);
        var full = Path.GetFullPath(Path.Combine(rootFull, name));
        var prefix = rootFull.EndsWith(Path.DirectorySeparatorChar) ? rootFull : rootFull + Path.DirectorySeparatorChar;

        return full.StartsWith(prefix, StringComparison.Ordinal) ? full : null;
    }
}
