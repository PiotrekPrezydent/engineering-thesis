namespace Dara.Contracts.Identity.Requests;

// the one-time login code the panel showed for this client
public record SignInClientRequest(string Code);
