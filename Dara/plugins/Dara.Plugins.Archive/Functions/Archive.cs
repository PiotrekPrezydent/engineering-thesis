using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Dara.Plugins.Archive.Configuration;
using Dara.Plugins.Archive.Guards;

namespace Dara.Plugins.Archive.Functions;

// sample plugin: zip files in the working folder of the device, by default the same folder as the one of the Files plugin.
// The folder and the limits are hidden parameters fixed by the installation; every path goes through the folder guard and
// every entry of an archive is checked against the target folder and the limits before anything is written
public class Archive
{
    private const string ArchivePattern = @"^[\w\- ]+\.zip$";

    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    // links are left out, so packing never reads outside the working folder
    private static readonly EnumerationOptions AllFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public string CreateArchive(
        [RegularExpression(ArchivePattern)] string archiveName,
        string sourceFolder = "",
        string workFolder = "",
        int maxArchiveMegabytes = 100,
        int maxEntries = 2000)
    {
        var maxBytes = MaxBytes(maxArchiveMegabytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);
        var folder = Folder(workFolder);
        var archivePath = folder.ResolveFile(CheckName(archiveName));
        var source = folder.Resolve(sourceFolder);
        if (!Directory.Exists(source))
            throw new DirectoryNotFoundException($"{Shown(sourceFolder)} does not exist");

        if (File.Exists(archivePath))
            throw new IOException($"{archiveName} already exists");

        var files = FileOperationException.Guard(Shown(sourceFolder),
            () => Directory.EnumerateFiles(source, "*", AllFiles).Select(path => new FileInfo(path)).ToList());
        if (files.Count > maxEntries)
            throw new IOException($"{Shown(sourceFolder)} has {files.Count} files, more than {maxEntries}");

        var total = FileOperationException.Guard(Shown(sourceFolder), () => files.Sum(file => file.Length));
        if (total > maxBytes)
            throw new IOException($"{Shown(sourceFolder)} holds {total} bytes, more than {maxArchiveMegabytes} MB");

        FileOperationException.Guard(archiveName, () => Pack(files, source, archivePath, archiveName, maxArchiveMegabytes));
        Console.WriteLine($"packed {files.Count} files, {total} bytes");
        return $"packed {files.Count} files ({total} bytes) into {archiveName}";
    }

    public string ExtractArchive(
        [RegularExpression(ArchivePattern)] string archiveName,
        string targetFolder,
        string workFolder = "",
        int maxArchiveMegabytes = 100,
        int maxEntries = 2000)
    {
        var maxBytes = MaxBytes(maxArchiveMegabytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);
        if (string.IsNullOrWhiteSpace(targetFolder))
            throw new ArgumentException("name the folder to unpack into", nameof(targetFolder));

        var folder = Folder(workFolder);
        var archive = new FileInfo(folder.ResolveFile(CheckName(archiveName)));
        var target = folder.Resolve(targetFolder);
        if (!archive.Exists)
            throw new FileNotFoundException($"{archiveName} does not exist");

        if (archive.Length > maxBytes)
            throw new IOException($"{archiveName} is larger than {maxArchiveMegabytes} MB");

        using var zip = FileOperationException.Guard(archiveName, () => ZipFile.OpenRead(archive.FullName));
        if (zip.Entries.Count > maxEntries)
            throw new IOException($"{archiveName} has {zip.Entries.Count} entries, more than {maxEntries}");

        // every entry first: its place inside the target folder, no file it would replace, the sum of the sizes
        var folders = new List<string>();
        var files = new List<(ZipArchiveEntry Entry, string Path)>();
        var seen = new HashSet<string>(PathComparer);
        long declared = 0;
        foreach (var entry in zip.Entries)
        {
            var path = Place(target, entry, archiveName, targetFolder);
            if (IsFolder(entry))
            {
                folders.Add(path);
                continue;
            }

            if (!seen.Add(path))
                throw new InvalidDataException($"{entry.FullName} is twice in {archiveName}");

            if (File.Exists(path) || Directory.Exists(path))
                throw new IOException($"{targetFolder}/{entry.FullName} already exists");

            declared += entry.Length;
            if (declared > maxBytes)
                throw new IOException($"{archiveName} unpacks to more than {maxArchiveMegabytes} MB");

            files.Add((entry, path));
        }

        var total = FileOperationException.Guard(targetFolder, () => Unpack(folders, files, archiveName, maxArchiveMegabytes));
        Console.WriteLine($"unpacked {files.Count} files, {total} bytes");
        return $"unpacked {files.Count} files ({total} bytes) into {targetFolder}";
    }

    public string ListArchive(
        [RegularExpression(ArchivePattern)] string archiveName,
        string workFolder = "",
        int maxEntries = 2000)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);
        var path = Folder(workFolder).ResolveFile(CheckName(archiveName));
        if (!File.Exists(path))
            throw new FileNotFoundException($"{archiveName} does not exist");

        using var zip = FileOperationException.Guard(archiveName, () => ZipFile.OpenRead(path));
        var files = zip.Entries.Where(entry => !IsFolder(entry)).ToList();
        var lines = files.Take(maxEntries).Select(entry => $"{entry.FullName} {entry.Length} bytes").ToList();
        var more = files.Count > maxEntries ? $"... and {files.Count - maxEntries} more; " : "";
        lines.Add($"{more}{files.Count} files, {files.Sum(entry => entry.Length)} bytes");
        return string.Join("\n", lines);
    }

    private static SandboxFolder Folder(string workFolder)
    {
        return new SandboxFolder(PluginDataFolder.Resolve(workFolder, "Files"));
    }

    // the pattern of the parameter, checked here too: an archive is a zip file right in the working folder
    private static string CheckName(string archiveName)
    {
        if (!Regex.IsMatch(archiveName, ArchivePattern))
            throw new ArgumentException($"{archiveName} is not an archive name like report.zip", nameof(archiveName));

        return archiveName;
    }

    // an entry never lands outside the target folder, whatever its name says
    private static string Place(string target, ZipArchiveEntry entry, string archiveName, string targetFolder)
    {
        string path;
        try
        {
            path = SandboxFolder.Within(target, entry.FullName);
        }
        catch (ArgumentException)
        {
            throw new InvalidDataException($"{entry.FullName} in {archiveName} leads out of {targetFolder}");
        }

        if (!IsFolder(entry) && PathComparer.Equals(path, target))
            throw new InvalidDataException($"{archiveName} has an entry without a name");

        return path;
    }

    private static bool IsFolder(ZipArchiveEntry entry)
    {
        return entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
    }

    // a file that cannot be packed ends the call and no half archive stays
    private static void Pack(List<FileInfo> files, string source, string archivePath, string archiveName, int maxArchiveMegabytes)
    {
        var created = false;
        try
        {
            using (var stream = new FileStream(archivePath, FileMode.CreateNew))
            {
                created = true;
                using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
                foreach (var file in files)
                {
                    var entryName = Path.GetRelativePath(source, file.FullName).Replace('\\', '/');
                    FileOperationException.Guard(entryName, () => zip.CreateEntryFromFile(file.FullName, entryName, CompressionLevel.Optimal));
                    Console.WriteLine($"packed {entryName} ({file.Length} bytes)");
                }
            }

            if (new FileInfo(archivePath).Length > MaxBytes(maxArchiveMegabytes))
                throw new FileOperationException($"{archiveName} would be larger than {maxArchiveMegabytes} MB");
        }
        catch
        {
            if (created)
                File.Delete(archivePath);

            throw;
        }
    }

    // the bytes written; an error takes back the files already unpacked
    private static long Unpack(List<string> folders, List<(ZipArchiveEntry Entry, string Path)> files, string archiveName, int maxArchiveMegabytes)
    {
        var maxBytes = MaxBytes(maxArchiveMegabytes);
        var written = new List<string>();
        long total = 0;
        try
        {
            folders.ForEach(path => Directory.CreateDirectory(path));
            foreach (var (entry, path) in files)
            {
                var budget = maxBytes - total;
                var bytes = FileOperationException.Guard(entry.FullName, () =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    using var input = entry.Open();
                    using var output = new FileStream(path, FileMode.CreateNew);
                    written.Add(path);
                    return Copy(input, output, budget, archiveName, maxArchiveMegabytes);
                });

                total += bytes;
                Console.WriteLine($"unpacked {entry.FullName} ({bytes} bytes)");
            }
        }
        catch
        {
            written.ForEach(File.Delete);
            throw;
        }

        return total;
    }

    // the sizes written in an archive may lie, so the bytes really unpacked count against the limit too
    private static long Copy(Stream input, Stream output, long budget, string archiveName, int maxArchiveMegabytes)
    {
        var buffer = new byte[81920];
        long copied = 0;
        int read;
        while ((read = input.Read(buffer)) > 0)
        {
            copied += read;
            if (copied > budget)
                throw new FileOperationException($"{archiveName} unpacks to more than {maxArchiveMegabytes} MB");

            output.Write(buffer, 0, read);
        }

        return copied;
    }

    private static string Shown(string relative)
    {
        return string.IsNullOrWhiteSpace(relative) ? "the working folder" : relative;
    }

    // a limit below 1 MB is a broken installation, not an empty archive
    private static long MaxBytes(int maxArchiveMegabytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxArchiveMegabytes, 1);
        return maxArchiveMegabytes * 1024L * 1024L;
    }
}
