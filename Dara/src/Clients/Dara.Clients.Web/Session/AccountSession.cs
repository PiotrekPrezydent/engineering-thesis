using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Clients.Web.Live;
using Dara.Contracts.Identity.Responses;

namespace Dara.Clients.Web.Session;

// the account of the panel cookie and its main client (the panel itself); Current is null when signed out;
// every call goes through the api classes, the session has no HttpClient of its own; signing out stops the hub
public sealed class AccountSession(AuthApi auth, AccountApi accounts, ClientsApi clients, AntiforgeryTokenStore antiforgery,
    ActingClientState acting, PanelHub hub, CrumbNames names)
{
    private Task? loading;

    public AccountResponse? Current { get; private set; }
    // the client the panel is when it acts for no other client
    public ClientResponse? MainClient { get; private set; }
    public bool Loaded { get; private set; }
    // why the last read failed; null after an answer, a 401 too
    public ApiProblem? Problem { get; private set; }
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
        // no answer or a failure of the server is no sign-out: a signed-in panel keeps its account, a starting one waits
        Problem = (account.Problem ?? main?.Problem) is { Status: not 401 } problem ? problem : null;
        if (Problem is not null)
        {
            Changed?.Invoke();
            return;
        }

        // both or none: a session may end between the two reads
        Current = main is { Ok: true } ? account.Value : null;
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
        return Current is null ? Problem?.Message ?? "Sign-in failed." : null;
    }

    // null when signed out; with a problem the server did not end the session, its cookie still works, so the panel
    // stays signed in and says so
    public async Task<ApiProblem?> SignOutAsync()
    {
        // the hub first, so it does not try again while the cookie goes
        await hub.StopAsync();
        var result = await auth.SignOutAsync();
        // 401: the session was over already
        if (result.Problem is { Status: not 401 } problem)
        {
            hub.Start();
            return problem;
        }

        SignOutLocal();
        return null;
    }

    // forgets the session in the browser only (a 401 or a logout)
    public void SignOutLocal()
    {
        _ = hub.StopAsync();
        Current = null;
        MainClient = null;
        Problem = null;
        Loaded = true;
        loading = Task.CompletedTask;
        antiforgery.Clear();
        names.Clear();
        acting.Reset();
        Changed?.Invoke();
    }
}
