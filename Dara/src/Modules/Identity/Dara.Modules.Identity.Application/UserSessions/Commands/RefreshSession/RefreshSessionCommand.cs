using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.UserSessions.RefreshTokens;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.RefreshSession;

// only clients have refresh tokens; the account panel keeps its session in a cookie
public record RefreshSessionCommand(string RefreshToken) : ICommand<ClientTokensResult>;
