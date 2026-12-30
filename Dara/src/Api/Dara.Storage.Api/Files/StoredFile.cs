namespace Dara.Storage.Api.Files;

// one entry of the list of a bucket: the key relative to the bucket, sha-256 in lower case
public sealed record StoredFile(string FileKey, string Hash);
