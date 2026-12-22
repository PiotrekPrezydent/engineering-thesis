using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Memory;

namespace Dara.Storage.Api;

// a small s3-like file server: objects are files of <root>/<bucket>/<key>, no signatures, one api key header. The
// plugins bucket also gives the plugins of its own build (Plugins/<name>/<name>.dll), read only under build/<name>.dll
public class Program
{
    private const string ApiKeyHeader = "X-Api-Key";
    private const string BuildFolder = "build/";
    private static readonly Regex AllowedName = new("^[a-z0-9._/-]+$", RegexOptions.Compiled);
    private static readonly Regex BuildFileName = new("^[A-Za-z0-9_-][A-Za-z0-9._-]*$", RegexOptions.Compiled);
    private static readonly Regex TemporaryFile = new(@"\.[0-9a-f]{32}\.tmp$", RegexOptions.Compiled);

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Dara/src/.env next to the build (Storage__ApiKeys__0) overrides appsettings.json; a variable of the process wins
        AddDotEnv(builder.Configuration, Path.Combine(AppContext.BaseDirectory, ".env"));

        var app = builder.Build();

        var section = app.Configuration.GetSection("Storage");
        var configuredRoot = section["Root"];

        // a relative root lies in the content root (the project folder with dotnet run), never in bin
        var root = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredRoot) ? ".data/storage" : configuredRoot, app.Environment.ContentRootPath);
        var pluginsBucket = section["PluginsBucket"];
        var buildPlugins = Path.Combine(AppContext.BaseDirectory, "Plugins");
        var maxBytes = section.GetValue<long?>("MaxObjectBytes") ?? 10485760;
        var keys = (section.GetSection("ApiKeys").Get<string[]>() ?? [])
            .Where(key => !string.IsNullOrEmpty(key))
            .Select(Encoding.UTF8.GetBytes)
            .ToArray();

        // held while an upload makes its folder and first file and while a delete removes an empty folder
        var folderLock = new Lock();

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

        // [{"fileKey":"...","hash":"..."}], keys relative to the bucket, sha-256 in lower case; no folder is an empty list
        app.MapGet("/{bucket}", async (string bucket, CancellationToken cancellationToken) =>
        {
            if (!IsSafeBucket(bucket))
            {
                return Results.Problem("Invalid bucket", statusCode: StatusCodes.Status400BadRequest, title: "InvalidName");
            }

            var files = new List<StoredFile>();
            var folder = Path.Combine(root, bucket);
            if (Directory.Exists(folder))
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (TemporaryFile.IsMatch(path))
                    {
                        continue;
                    }

                    var key = Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/');
                    await AddWithHashAsync(files, key, path, cancellationToken);
                }
            }

            if (bucket == pluginsBucket && Directory.Exists(buildPlugins))
            {
                // only the assembly named like its folder and its documentation: never a dependency or another .dll
                foreach (var pluginFolder in Directory.EnumerateDirectories(buildPlugins))
                {
                    var name = Path.GetFileName(pluginFolder);
                    foreach (var file in new[] { $"{name}.dll", $"{name}.documentation.json" })
                    {
                        if (BuildPluginPath(buildPlugins, BuildFolder + file) is { } path)
                        {
                            await AddWithHashAsync(files, BuildFolder + file, path, cancellationToken);
                        }
                    }
                }
            }

            return Results.Ok(files);
        });

        app.MapPut("/{bucket}/{**key}", async (string bucket, string key, HttpContext context) =>
        {
            var path = IsBuildKey(bucket, key) ? null : ResolvePath(root, bucket, key);
            if (path is null)
            {
                return Results.Problem("Invalid bucket or key", statusCode: StatusCodes.Status400BadRequest, title: "InvalidName");
            }

            if (context.Request.ContentLength > maxBytes)
            {
                return TooLarge();
            }

            // written aside and moved, so a reader never sees half a file
            var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            string etag;
            try
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                long total = 0;
                await using (var file = CreateWithFolder(temporary))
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
            // a build file that is not there is a missing object, like any other key
            var path = IsBuildKey(bucket, key) ? BuildPluginPath(buildPlugins, key) ?? Path.Combine(buildPlugins, "missing") : ResolvePath(root, bucket, key);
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
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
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
            var path = IsBuildKey(bucket, key) ? null : ResolvePath(root, bucket, key);
            if (path is null)
            {
                return Results.Problem("Invalid bucket or key", statusCode: StatusCodes.Status400BadRequest, title: "InvalidName");
            }

            lock (folderLock)
            {
                // the folder of a missing object may be missing too
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                // the folder of the bucket itself stays
                if (key.Contains('/'))
                {
                    DeleteWhenEmpty(Path.GetDirectoryName(path)!);
                }
            }

            return Results.NoContent();
        });

        app.Run();

        // build/ of the plugins bucket is read only: no upload or delete there
        bool IsBuildKey(string bucket, string key) => bucket == pluginsBucket && key.StartsWith(BuildFolder, StringComparison.OrdinalIgnoreCase);

        // the new file keeps its folder from being removed as empty
        FileStream CreateWithFolder(string path)
        {
            lock (folderLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                return File.Create(path);
            }
        }
    }

    // KEY=VALUE lines, Section__Key becomes Section:Key; a missing file and an empty value are ignored
    private static void AddDotEnv(ConfigurationManager configuration, string filePath)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(filePath))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0)
            {
                values[parts[0].Replace("__", ConfigurationPath.KeyDelimiter)] = parts[1];
            }
        }

        // right before the environment variables without a prefix, which come after appsettings
        IList<IConfigurationSource> sources = ((IConfigurationBuilder)configuration).Sources;
        var source = new MemoryConfigurationSource { InitialData = values };
        var index = sources.ToList().FindLastIndex(s => s is EnvironmentVariablesConfigurationSource { Prefix: null or "" });
        if (index < 0)
        {
            sources.Add(source);
        }
        else
        {
            sources.Insert(index, source);
        }
    }

    // the object is gone already, so a folder that another program holds open just stays
    private static void DeleteWhenEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // a file removed while the list is read is left out
    private static async Task AddWithHashAsync(List<StoredFile> files, string key, string path, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            var hash = await SHA256.HashDataAsync(stream, cancellationToken);
            files.Add(new StoredFile(key, Convert.ToHexStringLower(hash)));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
        }
    }

    // build/<name>.dll or build/<name>.documentation.json of Plugins/<name>/; null when the name is not safe or no such file
    private static string? BuildPluginPath(string buildPlugins, string key)
    {
        var file = key[BuildFolder.Length..];
        if (!BuildFileName.IsMatch(file))
        {
            return null;
        }

        var name = file.EndsWith(".documentation.json", StringComparison.Ordinal) ? file[..^".documentation.json".Length]
            : file.EndsWith(".dll", StringComparison.Ordinal) ? file[..^".dll".Length]
            : null;
        if (string.IsNullOrEmpty(name) || name.StartsWith('.'))
        {
            return null;
        }

        var path = Path.Combine(buildPlugins, name, file);
        return File.Exists(path) ? path : null;
    }

    private static bool IsSafeBucket(string bucket) =>
        AllowedName.IsMatch(bucket) && !bucket.Contains('/') && bucket is not ("." or "..");

    public sealed record StoredFile(string FileKey, string Hash);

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
