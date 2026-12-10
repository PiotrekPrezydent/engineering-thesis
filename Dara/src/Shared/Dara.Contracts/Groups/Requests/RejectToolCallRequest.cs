namespace Dara.Contracts.Groups.Requests;

// the client ran nothing, e.g. the method is disabled
public record RejectToolCallRequest(string Reason);
