namespace Dara.Modules.Identity.Application.Results;

// a registration code or a login code of the panel; the raw code is only here, the panel shows it once
public record ClientCode(string Code, DateTime ExpiresAt);
