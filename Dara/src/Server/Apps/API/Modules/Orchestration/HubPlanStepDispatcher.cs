using System.Text.Json;
using Dara.Server.Apps.API.Common.Hosting;
using Dara.Server.Apps.API.Common.Hubs;
using Dara.Server.Apps.API.Common.Presence;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;
using Dara.Shared.Contracts.Orchestration;
using Microsoft.AspNetCore.SignalR;

namespace Dara.Server.Apps.API.Modules.Orchestration;

// a step of orchestration goes to the newest hub connection of its client, which answers at once (TASK-ENG-046-D01,
// A11); the call has a result, so it goes through the untyped hub context (A3). Only the ack has a limit (A1), the
// result of the function comes later over http
public sealed class HubPlanStepDispatcher : IPlanStepDispatcher, IHostBound
{
    private HostServices? _host;

    public void Bind(IServiceProvider services)
    {
        _host = new HostServices(
            services.GetRequiredService<ClientPresenceTracker>(),
            services.GetRequiredService<IHubContext<AppHub>>(),
            services.GetRequiredService<PlanStepDispatchOptions>(),
            services.GetRequiredService<ILogger<HubPlanStepDispatcher>>());
    }

    public async Task<PlanStepDeliveryResult> DispatchAsync(PlanStepDelivery delivery, CancellationToken cancellationToken)
    {
        var host = _host ?? throw new InvalidOperationException($"{nameof(HubPlanStepDispatcher)} is used before the host is built");
        using var scope = host.Logger.BeginScope(new Dictionary<string, object>
        {
            ["ClientId"] = delivery.ClientId, ["AgentRunId"] = delivery.AgentRunId, ["StepId"] = delivery.StepId
        });

        var result = await SendAsync(host, delivery, cancellationToken);
        host.Logger.LogInformation("step {StepId} ({FunctionName}) for client {ClientId}: {Result}", delivery.StepId, delivery.FunctionName,
            delivery.ClientId, result);
        return result;
    }

    private static async Task<PlanStepDeliveryResult> SendAsync(HostServices host, PlanStepDelivery delivery, CancellationToken cancellationToken)
    {
        var connectionId = host.Presence.NewestConnectionId(delivery.ClientId);
        if (connectionId is null)
            return new PlanStepNotDelivered("the client is offline");

        using var ackTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ackTimeout.CancelAfter(host.Options.AckTimeout);

        ExecuteStepAck? ack;
        try
        {
            var request = new ExecuteStepRequest(delivery.StepId, delivery.FunctionId, delivery.FunctionName, Arguments(delivery));
            ack = await host.Hub.Clients.Client(connectionId).InvokeAsync<ExecuteStepAck?>(ClientMethods.ExecuteStep, request, ackTimeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new PlanStepNotDelivered($"no ack in {host.Options.AckTimeout.TotalSeconds} s");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // the connection closed, the client has no handler or its handler threw
            return new PlanStepNotDelivered(exception.Message);
        }

        if (ack is null || ack.StepId != delivery.StepId)
            return new PlanStepNotDelivered($"the client answered for another step ({ack?.StepId})");

        return ack.Accepted ? new PlanStepAccepted() : new PlanStepRejected(ack.Reason ?? "the client rejected the step");
    }

    // the values are json the module checked, each one goes as it is
    private static IReadOnlyDictionary<string, JsonElement> Arguments(PlanStepDelivery delivery)
    {
        var arguments = new Dictionary<string, JsonElement>();
        foreach (var argument in delivery.Arguments)
        {
            using var document = JsonDocument.Parse(argument.Json);
            arguments[argument.Name] = document.RootElement.Clone();
        }

        return arguments;
    }

    private sealed record HostServices(ClientPresenceTracker Presence, IHubContext<AppHub> Hub, PlanStepDispatchOptions Options,
        ILogger<HubPlanStepDispatcher> Logger);
}
