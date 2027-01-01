using System.Net;
using System.Text.RegularExpressions;
using Dara.Clients.Web.Components.Clients;
using Dara.Clients.Web.Components.Groups;
using Dara.Clients.Web.UnitTests.Support;
using Dara.Contracts.Errors;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Values;
using Dara.Testing;

namespace Dara.Clients.Web.UnitTests.Groups;

// agent runs on the screens of the panel: who gets which button, what a device really ran and how often the server is asked
public sealed class AgentRunScreensTests : IAsyncLifetime
{
    private static readonly Guid Author = Guid.NewGuid();
    private static readonly Guid Phone = Guid.NewGuid();
    private static readonly Guid GroupId = Guid.NewGuid();

    private readonly Dictionary<Guid, AgentRunResponse> _runs = [];
    private HubServer _hub = null!;
    private Panel _panel = null!;

    public async ValueTask InitializeAsync()
    {
        _hub = await HubServer.StartAsync();
        _panel = new Panel(_hub.Origin);
        _panel.Server.Answer = Answer;
    }

    [Theory]
    [InlineData(true, false, "Approve", "Reject", "Cancel")]
    [InlineData(false, true, "Cancel")]
    [InlineData(false, false)]
    public async Task OnlyTheAuthorDecidesAboutThePlanAndTheOwnerOfTheGroupCancels(bool isAuthor, bool isOwner, params string[] buttons)
    {
        var run = Add(AgentRunStatuses.AwaitingApproval, Step("Battery.GetLevel", PlanStepStatuses.Pending));

        var card = await OpenCardAsync(run, isAuthor ? Author : Phone, isOwner);

        var html = await card.HtmlAsync();
        Assert.Contains("Battery.GetLevel", html);
        Assert.Equal(buttons, Regex.Matches(html, "<button[^>]*>([^<]*)</button>").Select(m => m.Groups[1].Value));
    }

    // every card that read its run draws the list again, also the cards next to it
    [Fact]
    public async Task RunsOfAChannelAreReadOnceAlsoTheOneTheServerHides()
    {
        var hidden = Guid.NewGuid();
        Guid[] runs = [Add(AgentRunStatuses.Completed), hidden, Add(AgentRunStatuses.Completed), Add(AgentRunStatuses.Completed)];
        _panel.Server.Answer = request => request.RequestUri!.AbsolutePath == GroupRoutes.Messages(GroupId)
            ? StubServer.Json(new ListResponse<GroupMessageResponse>(runs.Select(Prompt).ToList()))
            : Answer(request);

        var list = await _panel.OpenAsync<MessageList>(("GroupId", GroupId), ("Channel", MessageChannels.Agent));

        Assert.Contains("Only the author of this run", await list.HtmlAsync());
        Assert.All(runs, run => Assert.Equal(1, ReadsOf(run)));
    }

    [Fact]
    public async Task HistoryOfADeviceHasOnlyTheCallsThatWentToIt()
    {
        Add(AgentRunStatuses.Rejected, Step("Files.Delete", PlanStepStatuses.Cancelled));
        Add(AgentRunStatuses.Completed, Step("Battery.GetLevel", PlanStepStatuses.Completed, "{}"),
            Step("Audio.SetVolume", PlanStepStatuses.Completed, "{}") with { ExecutorId = Guid.NewGuid() });

        var html = await (await OpenHistoryAsync()).HtmlAsync();

        Assert.Contains("Battery.GetLevel", html);
        Assert.DoesNotContain("Files.Delete", html);
        Assert.DoesNotContain("Audio.SetVolume", html);
    }

    // a cancelled run ends at once, its step in progress when the device lets go of the call; the signal of that may be lost
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelledRunIsReadAgainUntilItsLastStepEnds(bool inHistory)
    {
        var step = Step("Camera.Record", PlanStepStatuses.Requested, "{}");
        var cancelled = Add(AgentRunStatuses.Cancelled, step);
        var completed = Add(AgentRunStatuses.Completed, Step("Battery.GetLevel", PlanStepStatuses.Completed, "{}"));
        var screen = inHistory ? await OpenHistoryAsync() : await OpenCardAsync(cancelled, Author);
        _runs[cancelled] = _runs[cancelled] with { Steps = [step with { Status = PlanStepStatuses.Failed, FailureReason = "the camera was busy" }] };

        _panel.Hub.Start();

        await Eventually.WaitUntilAsync(async () => (await screen.HtmlAsync()).Contains("the camera was busy"), "the end of the step is on the screen");
        Assert.Equal(inHistory ? 1 : 0, ReadsOf(completed));
    }

    private Task<Screen> OpenCardAsync(Guid run, Guid reader, bool isOwner = false) =>
        _panel.OpenAsync<AgentRunCard>(("AgentRunId", run), ("OwnMemberId", reader), ("IsGroupOwner", isOwner));

    private Task<Screen> OpenHistoryAsync() => _panel.OpenAsync<ToolCallHistory>(("Client",
        new ClientResponse(Phone, Guid.NewGuid(), ClientKinds.PluginHost, false, "Phone", "Phone", false, DateTime.UnixEpoch, null, true)));

    private int ReadsOf(Guid run) => _panel.Server.ActAsOf(AgentRunRoutes.AgentRun(run)).Count;

    private HttpResponseMessage? Answer(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == ToolCallRoutes.Assigned)
            return StubServer.Json(new ListResponse<AssignedToolCallResponse>([]));
        if (path == AgentRunRoutes.Prefix)
            return StubServer.Json(new ListResponse<AgentRunSummaryResponse>(_runs.Values.Select(Summary).ToList()));
        if (!path.StartsWith(AgentRunRoutes.Prefix, StringComparison.Ordinal))
            return null;

        return _runs.TryGetValue(Guid.Parse(path[^36..]), out var run)
            ? StubServer.Json(run)
            : StubServer.Problem(HttpStatusCode.NotFound, CommonErrorCodes.NotFound);
    }

    private Guid Add(string status, params PlanStepResponse[] steps)
    {
        var id = Guid.NewGuid();
        var ended = status == AgentRunStatuses.AwaitingApproval ? (DateTime?)null : DateTime.UnixEpoch;
        _runs[id] = new AgentRunResponse(id, GroupId, Author, Guid.NewGuid(), "prompt", status, null, Guid.NewGuid(), "google", "gemini",
            DateTime.UnixEpoch, ended, [Author, Phone], [], steps, 0, 0);
        return id;
    }

    // sent: the arguments of its call, null for a step nobody requested
    private static PlanStepResponse Step(string method, string status, string? sent = null) =>
        new(Guid.NewGuid(), 1, Phone, "Phone", false, Guid.NewGuid(), method, "{}", status, sent, null, null);

    private static AgentRunSummaryResponse Summary(AgentRunResponse run) =>
        new(run.AgentRunId, run.GroupId, run.AuthorId, run.Prompt, run.Status, null, run.StartedAt, run.EndedAt, run.Steps.Count);

    private static GroupMessageResponse Prompt(Guid run) => new(Guid.NewGuid(), MessageChannels.Agent,
        new MessageAuthorResponse(MessageAuthorKinds.Member, Author, "Anna"),
        new MessageContentResponse(MessageContentKinds.Text, "prompt", null, null, null), DateTime.UnixEpoch, run);

    public async ValueTask DisposeAsync()
    {
        await _panel.DisposeAsync();
        await _hub.DisposeAsync();
    }
}
