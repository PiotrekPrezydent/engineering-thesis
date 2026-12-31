namespace Dara.Modules.Plugins.Application.Files;

// how files are sent to and read from one type of file storage server; a new type is a new implementation the host gives
// to the module, nothing else in Plugins changes. A file key is a path on the server with / between folders; every method
// throws FileStorageUnavailableException when the server cannot be reached
public interface IFileStorageHandler
{
    // the ServerTypeName of the servers this handler talks to
    string ServerTypeName { get; }

    // every file of the server, also the ones Dara did not upload; files under the skipped folder may be left out, so the
    // server does not read them only to give their hashes
    Task<IReadOnlyList<StoredFile>> ListAsync(FileStorageServerInfo server, string skippedFolder, CancellationToken cancellationToken = default);

    // replaces a file with the same key; FileTooLargeForStorageException when the server takes no file this large
    Task UploadAsync(FileStorageServerInfo server, string fileKey, Stream content, CancellationToken cancellationToken = default);

    // null when there is no file with the key
    Task<Stream?> OpenAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default);

    // no error when there is no file
    Task DeleteAsync(FileStorageServerInfo server, string fileKey, CancellationToken cancellationToken = default);
}
