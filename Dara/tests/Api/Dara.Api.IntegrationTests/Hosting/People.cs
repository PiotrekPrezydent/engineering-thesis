using Dara.Contracts.Identity.Responses;

namespace Dara.Api.IntegrationTests.Hosting;

// PanelId is the main client of the account
public sealed record Account(Guid Id, string Login, Guid PanelId, Caller Panel);

public sealed record Device(Guid Id, string Name, AuthTokensResponse Tokens, Caller Caller);
