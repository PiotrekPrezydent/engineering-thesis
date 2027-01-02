namespace Dara.Clients.Desktop.Device;

// what the user typed on the first screen: a registration code makes a new client with this name, a login code signs in
// a client registered before, which keeps its name
public sealed record SignInForm(string Server, string Code, bool IsNewDevice, string? Name);
