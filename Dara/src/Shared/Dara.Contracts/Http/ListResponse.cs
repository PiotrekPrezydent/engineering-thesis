namespace Dara.Contracts.Http;

// the envelope of every list; only messages and agent runs come in pages, the cursor is opaque text for the next one
public record ListResponse<T>(IReadOnlyList<T> Items, string? NextCursor = null);
