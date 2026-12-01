using System.Text.Json;

namespace Dara.Shared.Contracts.Orchestration;

// the server asks one client to run one step of a plan (ClientMethods.ExecuteStep, a call with a result): the function
// by its id (ClientFunctionDto.FunctionId), its name (Class.Method) to check that both sides mean the same method, and
// the values by parameter name; the client answers at once with ExecuteStepAck and sends the result later over http
// with the same StepId (AgentRunRoutes.StepResult)
public record ExecuteStepRequest(Guid StepId, Guid FunctionId, string FunctionName, IReadOnlyDictionary<string, JsonElement> Arguments);
