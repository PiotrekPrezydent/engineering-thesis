namespace Dara.Contracts.Plugins.Responses;

// the last scan of a server: StartedAt is null when there is no result yet, EndedAt while it runs, FailureReason (a text for
// people) when it did not fail. The next scan takes the waiting files, the ones over its limit and the ones the server did not give
public record StorageServerScanResponse(
    DateTime? StartedAt,
    DateTime? EndedAt,
    int AddedPluginCount,
    int UpdatedPluginCount,
    int WaitingFileCount,
    string? FailureReason,
    IReadOnlyList<RefusedFileResponse> RefusedFiles);
