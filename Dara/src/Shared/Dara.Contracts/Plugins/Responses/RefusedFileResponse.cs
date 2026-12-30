namespace Dara.Contracts.Plugins.Responses;

// a file of the server that cannot be a plugin, with the reason for people; it is tried again when it changes
public record RefusedFileResponse(string FileKey, string Reason);
