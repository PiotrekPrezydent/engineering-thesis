using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns;

// a participant of the run: a connected member with the tools it offered at the start
public record MemberSnapshot(MemberId MemberId, UserId UserId, string Name, IReadOnlyList<RunTool> Tools) : IValueObject;
