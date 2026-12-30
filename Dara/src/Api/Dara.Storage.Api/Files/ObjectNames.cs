using System.Text.RegularExpressions;

namespace Dara.Storage.Api.Files;

// the names of buckets and keys and the files they mean
public static class ObjectNames
{
    // 255 characters of a file name less the ending of a temporary file
    private const int MaxSegmentLength = 218;

    // \z and not $, which also takes a new line at the end
    private static readonly Regex AllowedName = new(@"^[a-z0-9._/-]+\z", RegexOptions.Compiled);
    private static readonly Regex TemporaryFile = new(@"\.[0-9a-f]{32}\.tmp\z", RegexOptions.Compiled);

    public static bool IsSafeBucket(string bucket)
    {
        return AllowedName.IsMatch(bucket) && !bucket.Contains('/') && bucket is not ("." or "..") && bucket.Length <= MaxSegmentLength;
    }

    // null when the names are not safe; the file always lies inside the root
    public static string? ResolvePath(string root, string bucket, string key)
    {
        if (string.IsNullOrEmpty(key) || !IsSafeBucket(bucket) || !AllowedName.IsMatch(key))
            return null;

        // empty segments also reject absolute paths and a trailing slash
        if (key.Split('/').Any(segment => segment.Length is 0 or > MaxSegmentLength || segment is "." or ".."))
            return null;

        var rootFull = Path.GetFullPath(root);
        var full = Path.GetFullPath(Path.Combine(rootFull, bucket, key));
        var prefix = rootFull.EndsWith(Path.DirectorySeparatorChar) ? rootFull : rootFull + Path.DirectorySeparatorChar;

        // the list hides temporary files, so no object may be named like one; the full path is checked, because windows
        // drops a dot at the end of a name
        return full.StartsWith(prefix, StringComparison.Ordinal) && !IsTemporary(full) ? full : null;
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
