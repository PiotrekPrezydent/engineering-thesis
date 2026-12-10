namespace Dara.Contracts.Identity.Requests;

// a sign-in of the panel; any other client signs in with a code, never with the password
public record SignInAccountRequest(string Login, string Password);
