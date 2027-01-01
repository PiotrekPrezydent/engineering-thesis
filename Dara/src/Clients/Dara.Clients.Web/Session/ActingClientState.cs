using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Responses;
using Microsoft.JSInterop;

namespace Dara.Clients.Web.Session;

// the one place that says for whom the panel acts: null is the main client of the session, else a client the server
// accepted in X-Act-As; PanelHttp puts it into every call and Changed tells the rest; the choice is kept in
// sessionStorage of the tab (panel.js), so a reload of the page keeps it
public sealed class ActingClientState(ClientsApi clients, IJSRuntime js)
{
    // actAs of one call for the main client of the session: no header, whatever the panel acts as
    public static readonly Guid MainClient = PanelHttp.MainClient;

    public ClientResponse? ActingClient { get; private set; }
    public Guid? ActingClientId => ActingClient?.ClientId;
    public event Action? Changed;

    // asks the server for the client with the new header and switches only after a 200; a refusal (400 invalid_act_as)
    // changes nothing and comes back as the problem
    public async Task<ApiProblem?> ActAsAsync(Guid clientId, CancellationToken cancellation = default)
    {
        var result = await clients.GetMeAsync(clientId, cancellation);
        if (!result.Ok || result.Value is null)
            return result.Problem ?? ApiProblem.Local("The server did not return the client.");

        ActingClient = result.Value;
        await js.InvokeVoidAsync("daraActing.save", clientId.ToString());
        Changed?.Invoke();
        return null;
    }

    // the same client under a new name: nothing is read or connected again
    public void Rename(Guid clientId, string name)
    {
        if (ActingClientId == clientId)
            ActingClient = ActingClient! with { Name = name };
    }

    // back to the main client of the session
    public void Reset()
    {
        if (ActingClient is null)
            return;

        ActingClient = null;
        _ = js.InvokeVoidAsync("daraActing.forget").AsTask();
        Changed?.Invoke();
    }

    // after a reload of the page: the client chosen in this tab, checked by the server again. With a problem the panel is
    // its main client; only a refusal forgets the choice, after a failure the next reload tries it again
    public async Task<ApiProblem?> RestoreAsync()
    {
        var saved = await js.InvokeAsync<string?>("daraActing.load");
        if (!Guid.TryParse(saved, out var clientId))
            return null;

        var problem = await ActAsAsync(clientId);
        if (problem is not null && (problem.IsGone || problem.Is(CommonErrorCodes.InvalidActAs)))
            await js.InvokeVoidAsync("daraActing.forget");
        return problem;
    }
}
