namespace Dara.Contracts.Notifications;

// also when the scan failed; its result is in GET /storage-servers/{id}/scan
public record StorageServerScanEndedNotification(Guid ServerId);
