using System.Text.Json;

namespace Dara.Shared.Contracts.Orchestration;

// the end of a step from the client it went to; the step id is in the route (AgentRunRoutes.StepResult). Succeeded
// takes the value of the function in Result (none or null for a function without a result), otherwise Error says what
// went wrong; lengths in StepResultLimits
public record StepResultRequest(bool Succeeded, JsonElement? Result, string? Error);
