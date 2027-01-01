using Dara.Clients.Web.Api.Groups;
using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Notifications;
using Microsoft.AspNetCore.Components;

namespace Dara.Clients.Web.Components.Groups;

// one agent run on the screen, in the card under its prompt and on its own page: read again on the signals of this run
// only; its author decides on the plan, the owner of the group also cancels
public abstract class AgentRunView : LiveComponent
{
    private Guid loadedId;
    // a later read wins over an earlier one that answers late
    private int reads;

    [Inject] protected AgentRunsApi Runs { get; set; } = default!;

    [Parameter, EditorRequired] public Guid AgentRunId { get; set; }

    protected AgentRunResponse? Run { get; private set; }
    protected ApiProblem? Problem { get; private set; }
    protected bool IsLoading { get; private set; } = true;
    protected bool IsBusy { get; private set; }

    // the client the panel acts as
    protected abstract Guid? OwnClientId { get; }
    protected abstract bool IsGroupOwned { get; }

    protected bool IsAuthor => Run is not null && Run.AuthorId == OwnClientId;
    protected bool CanDecide => IsAuthor && Run!.Status == AgentRunStatuses.AwaitingApproval;
    protected bool CanCancel => IsActive && (IsAuthor || IsGroupOwned);
    protected bool ShowsTemplate => !string.IsNullOrWhiteSpace(Run?.AnswerTemplate)
        && Run.Status is AgentRunStatuses.AwaitingApproval or AgentRunStatuses.Executing;
    // the server does not show this run to the client
    protected bool IsHidden => Run is null && Problem?.IsGone == true;

    // a cancelled run ends at once, its step in progress a moment later
    private bool IsStepInProgress => Run?.Steps.Any(s => s.Status == PlanStepStatuses.Requested) == true;
    private bool IsActive => Run?.Status is AgentRunStatuses.PlanGenerating or AgentRunStatuses.AwaitingApproval or AgentRunStatuses.Executing;

    protected override void OnInitialized()
    {
        On<ExecutionPlanCreatedNotification>(signal => Touch(signal.AgentRunId));
        On<ExecutionPlanGenerationFailedNotification>(signal => Touch(signal.AgentRunId));
        On<AgentRunStatusChangedNotification>(signal => Touch(signal.AgentRunId));
        On<PlanStepStatusChangedNotification>(signal => Touch(signal.AgentRunId));
        On<AgentRunEndedNotification>(signal => Touch(signal.AgentRunId));
        OnConnected(OnResynced);
    }

    protected override async Task OnParametersSetAsync()
    {
        // the list around the cards is drawn again after every read of a card, so one without a run does not read again here
        if (loadedId == AgentRunId)
            return;

        loadedId = AgentRunId;
        IsLoading = true;
        Run = null;
        await LoadAsync();
    }

    // after every read that gave the run
    protected virtual Task OnRunReadAsync(AgentRunResponse run) => Task.CompletedTask;

    protected virtual void OnDecided(string text)
    {
    }

    protected void ReloadRun() => Reload(LoadAsync);

    protected Task ApproveAsync() => DecideAsync(Runs.ApproveAsync, "Plan approved.");
    protected Task RejectAsync() => DecideAsync(Runs.RejectAsync, "Plan rejected.");
    protected Task CancelAsync() => DecideAsync(Runs.CancelAsync, "Run cancelled.");

    private async Task LoadAsync()
    {
        var read = ++reads;
        var result = await Runs.GetAsync(AgentRunId);
        if (read != reads)
            return;

        IsLoading = false;
        Problem = result.Problem;
        if (result.Ok || result.Problem!.IsGone)
            Run = result.Value;
        if (result.Ok && Run is not null)
            await OnRunReadAsync(Run);
    }

    private async Task DecideAsync(Func<Guid, CancellationToken, Task<ApiResult>> decision, string done)
    {
        IsBusy = true;
        try
        {
            var result = await decision(AgentRunId, default);
            if (result.Ok)
                OnDecided(done);
            await LoadAsync();
            Problem = result.Problem ?? Problem;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Touch(Guid agentRunId)
    {
        if (agentRunId == AgentRunId)
            ReloadRun();
    }

    // after a new connection only a run that may have changed is read again
    private void OnResynced()
    {
        if (IsActive || IsStepInProgress || (Run is null && !IsHidden))
            ReloadRun();
    }
}
