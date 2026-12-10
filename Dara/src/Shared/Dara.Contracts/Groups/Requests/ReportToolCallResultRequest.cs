namespace Dara.Contracts.Groups.Requests;

// ResultJson is the returned value as json text (null for a method without a result), Error says what went wrong when
// the call did not succeed; their lengths are in ToolCallResultLimits
public record ReportToolCallResultRequest(bool Succeeded, string? ResultJson, string? Error);
