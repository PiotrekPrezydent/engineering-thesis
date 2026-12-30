namespace Dara.Clients.Sdk.State;

// instance.lock in the folder of the instance, held open for as long as the client lives: one client per folder, also
// between processes. The system lets go of it when the process ends in any way, so a crash leaves no lock behind; the
// empty file itself stays, removing it would race with the next client that opens it
internal sealed class InstanceLock : IDisposable
{
    public const string FileName = "instance.lock";

    private readonly string _folder;
    private readonly Lock _lock = new();
    private FileStream? _file;

    public InstanceLock(string folder)
    {
        _folder = folder;
    }

    // throws InstanceInUseException when another client holds the folder; a second call of the same client does nothing
    public void Acquire()
    {
        lock (_lock)
        {
            if (_file != null)
                return;

            Directory.CreateDirectory(_folder);
            try
            {
                _file = new FileStream(Path.Combine(_folder, FileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException e)
            {
                throw new InstanceInUseException(_folder, e);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _file?.Dispose();
            _file = null;
        }
    }
}
