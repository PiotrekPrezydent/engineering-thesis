namespace Dara.BuildingBlocks.Infrastructure.Refusals;

// the code is the one clients read (Dara.Contracts.Errors)
public sealed record Refusal(RefusalKind Kind, string Code);
