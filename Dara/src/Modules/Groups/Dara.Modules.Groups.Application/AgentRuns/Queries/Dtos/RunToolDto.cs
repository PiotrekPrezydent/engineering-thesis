namespace Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

// a tool the run froze at its start and the member that runs it
public record RunToolDto(Guid InstallationId, string MethodKey, Guid MemberId, string MemberName, string Description);
