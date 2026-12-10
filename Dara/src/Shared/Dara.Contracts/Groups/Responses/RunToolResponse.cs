namespace Dara.Contracts.Groups.Responses;

// two installations may have the same method, so the pair of InstallationId and MethodKey names the tool
public record RunToolResponse(
    Guid InstallationId,
    string MethodKey,
    Guid MemberId,
    string MemberName,
    string Description);
