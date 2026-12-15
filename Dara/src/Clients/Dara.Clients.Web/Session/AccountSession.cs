using System.Net.Http.Json;
using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Session;

// the account of the panel cookie; Current is null when signed out
public sealed class AccountSession(HttpClient http)
{
    private Task? loading;

    public AccountResponse? Current { get; private set; }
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
        try
        {
            using var response = await http.GetAsync(AccountRoutes.Account);
            Current = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<AccountResponse>() : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or System.Text.Json.JsonException)
        {
            Current = null;
        }

        Loaded = true;
        Changed?.Invoke();
    }

    // null when signed in, else the message for the login form
    public async Task<string?> SignInAsync(string login, string password)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(AuthRoutes.AccountLogin, new SignInAccountRequest(login, password));
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                return "Wrong login or password";
            if (!response.IsSuccessStatusCode)
                return ApiProblem.From((int)response.StatusCode, await response.Content.ReadAsStringAsync()).Message;
        }
        catch (HttpRequestException)
        {
            return "The server cannot be reached.";
        }

        await ReloadAsync();
        return Current is null ? "Sign-in failed." : null;
    }

    public async Task SignOutAsync()
    {
        try
        {
            using var response = await http.PostAsync(AuthRoutes.Logout, null);
        }
        catch (HttpRequestException)
        {
            // the cookie may stay, the next call shows the login page
        }

        SignOutLocal();
    }

    // forgets the account in the browser only (a 401 or a logout)
    public void SignOutLocal()
    {
        Current = null;
        Loaded = true;
        loading = Task.CompletedTask;
        Changed?.Invoke();
    }
}
