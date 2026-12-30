using Dara.Plugins.Notes.Guards;

namespace Dara.Plugins.Notes.Storage;

// one writer of a folder of notes at a time, also between two processes of the device: the writer holds the lock file,
// which stays in the folder
internal static class NotesLock
{
    private const string FileName = "notes.lock";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    public static FileStream Take(string folder)
    {
        return FileOperationException.Guard("the folder of the notes", () => Open(Path.Combine(folder, FileName)));
    }

    private static FileStream Open(string path)
    {
        var until = DateTime.UtcNow + Wait;
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < until)
            {
                Thread.Sleep(50);
            }
            catch (IOException)
            {
                throw new FileOperationException("the notes are busy, try again");
            }
        }
    }
}
