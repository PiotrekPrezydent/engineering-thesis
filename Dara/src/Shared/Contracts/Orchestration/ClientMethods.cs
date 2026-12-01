namespace Dara.Shared.Contracts.Orchestration;

// hub methods of the client that return a result to the server; TypedSignalR.Client 2.0.0 takes no receiver method with
// a result, so they are not in IAppHubClient and a client registers them by hand (HubConnection.On<TRequest, TResult>)
public static class ClientMethods
{
    // ExecuteStepRequest in, ExecuteStepAck out
    public const string ExecuteStep = "ExecuteStep";
}
