using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Contracts.Identity.Responses;

namespace Dara.Clients.Web.Session;

// the account of the panel cookie and its main client (the panel itself); Current is null when signed out;
// every call goes through the api classes, the session has no HttpClient of its own
public sealed class AccountSession(AuthApi auth, AccountApi accounts, ClientsApi clients, AntiforgeryTokenStore antiforgery,
    ActingClientState acting)
{
    private Task? loading;

    public AccountResponse? Current { get; private set; }
    // the client the panel is when it acts for no other client
    public ClientResponse? MainClient { get; private set; }
    public bool Loaded { get; private set; }
    public event Action? Changed;

    // reads GET /account once; later calls wait for the same read
    public Task EnsureLoadedAsync() => loading ??= LoadAsync();

    public async Task ReloadAsync()
    {
        loading = LoadAsync();
        await loading;
    }

    private async Task LoadAsync()
    {
        var account = await accounts.GetAsync();
        var main = account.Ok ? await clients.GetMeAsync(PanelHttp.MainClient) : null;

        Current = account.Ok ? account.Value : null;
        MainClient = main?.Value;
        Loaded = true;
        Changed?.Invoke();
    }

    // null when signed in, else the sentence for the login form
    public async Task<string?> SignInAsync(string login, string password)
    {
        var result = await auth.SignInAsync(login, password);
        if (!result.Ok)
            return result.Problem!.Message;

        acting.Reset();
        antiforgery.Clear();
        await ReloadAsync();
        return Current is null ? "Sign-in failed." : null;
    }

    public async Task SignOutAsync()
    {
        // when the server cannot be reached the cookie may stay; the next call shows the login page
        await auth.SignOutAsync();
        SignOutLocal();
    }

    // forgets the session in the browser only (a 401 or a logout)
    public void SignOutLocal()
    {
        Current = null;
        MainClient = null;
        Loaded = true;
        loading = Task.CompletedTask;
        antiforgery.Clear();
        acting.Reset();
        Changed?.Invoke();
    }
}
