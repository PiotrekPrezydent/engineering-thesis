using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Identity.Application.UserSessions.Queries.GetRecentlyEndedSignIns;

// clients with an earlier sign-in whose access token may still be valid, so the host refuses it after a restart too;
// every sign-in from before EndedAt is over
public record GetRecentlyEndedSignInsQuery(DateTime Since) : IQuery<List<(Guid ClientId, DateTime EndedAt)>>;
