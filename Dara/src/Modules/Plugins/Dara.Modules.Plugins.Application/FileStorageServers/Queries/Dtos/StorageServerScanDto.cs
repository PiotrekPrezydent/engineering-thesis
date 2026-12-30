namespace Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;

// StartedAt is null when there is no result yet, EndedAt while the scan runs, FailureReason when it did not fail
public record StorageServerScanDto(
    DateTime? StartedAt,
    DateTime? EndedAt,
    int AddedPluginCount,
    int UpdatedPluginCount,
    int WaitingFileCount,
    string? FailureReason,
    IReadOnlyList<RefusedFileDto> RefusedFiles);
