namespace Dara.Modules.Plugins.Application.Files;

// how files are sent to and read from one type of file storage server; a new type is a new implementation the host gives
// to the module, nothing else in Plugins changes
public interface IFileStorageHandler
{
    // the TypeName of the servers this handler talks to
    string TypeName { get; }

    // replaces a file at the same place; FileStorageUnavailableException when the server cannot be reached
    Task UploadAsync(FileStorageServerInfo server, StoredFileLocation location, Stream content, CancellationToken cancellationToken = default);

    // null when there is no file at the place
    Task<Stream?> OpenAsync(FileStorageServerInfo server, StoredFileLocation location, CancellationToken cancellationToken = default);

    // no error when there is no file
    Task DeleteAsync(FileStorageServerInfo server, StoredFileLocation location, CancellationToken cancellationToken = default);
}
