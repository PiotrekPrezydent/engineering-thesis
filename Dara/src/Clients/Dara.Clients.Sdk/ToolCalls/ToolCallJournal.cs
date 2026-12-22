namespace Dara.Clients.Sdk.ToolCalls;

// the tool calls whose method started and whose answer the server does not have yet: one empty file per call,
// running-calls/<id> in the folder of the instance. It outlives a kill of the client, so the next start knows which calls
// must not run again
internal sealed class ToolCallJournal
{
    private readonly string _folder;

    public ToolCallJournal(string dataFolder)
    {
        _folder = Path.Combine(dataFolder, "running-calls");
    }

    public HashSet<Guid> Read()
    {
        if (!Directory.Exists(_folder))
            return [];

        return Directory.EnumerateFiles(_folder)
            .Select(path => Guid.TryParse(Path.GetFileName(path), out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
    }

    // on the disk when it returns; throws when the mark could not be written
    public void Add(Guid toolCallId)
    {
        Directory.CreateDirectory(_folder);
        using var file = new FileStream(PathOf(toolCallId), FileMode.Create, FileAccess.Write, FileShare.None);
        file.Flush(flushToDisk: true);
    }

    // a mark that stays only makes the next start look for a call that ended already
    public void Remove(Guid toolCallId)
    {
        try
        {
            File.Delete(PathOf(toolCallId));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string PathOf(Guid toolCallId)
    {
        return Path.Combine(_folder, toolCallId.ToString("N"));
    }
}
