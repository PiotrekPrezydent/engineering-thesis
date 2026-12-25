using System.Text.RegularExpressions;

namespace Dara.Storage.Api.Files;

// the names of buckets and keys and the files they mean
public static class ObjectNames
{
    private static readonly Regex AllowedName = new("^[a-z0-9._/-]+$", RegexOptions.Compiled);
    private static readonly Regex TemporaryFile = new(@"\.[0-9a-f]{32}\.tmp$", RegexOptions.Compiled);

    public static bool IsSafeBucket(string bucket)
    {
        return AllowedName.IsMatch(bucket) && !bucket.Contains('/') && bucket is not ("." or "..");
    }

    // null when the names are not safe; the file always lies inside the root
    public static string? ResolvePath(string root, string bucket, string key)
    {
        if (string.IsNullOrEmpty(key) || !IsSafeBucket(bucket) || !AllowedName.IsMatch(key))
            return null;

        // empty segments also reject absolute paths and a trailing slash
        if (key.Split('/').Any(segment => segment.Length == 0 || segment is "." or ".."))
            return null;

        var rootFull = Path.GetFullPath(root);
        var full = Path.GetFullPath(Path.Combine(rootFull, bucket, key));
        var prefix = rootFull.EndsWith(Path.DirectorySeparatorChar) ? rootFull : rootFull + Path.DirectorySeparatorChar;

        return full.StartsWith(prefix, StringComparison.Ordinal) ? full : null;
    }

    // the file an upload writes to, next to the object it becomes
    public static string TemporaryPath(string path)
    {
        return $"{path}.{Guid.NewGuid():N}.tmp";
    }

    public static bool IsTemporary(string path)
    {
        return TemporaryFile.IsMatch(path);
    }
}
