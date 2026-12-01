namespace Dara.Server.Modules.Orchestration.Integration;

// a step of the plan in a readable form: the device and function the run saw, the arguments as one json object with
// {{result:N}} for results of earlier steps
public record PlanStepSnapshot(
    Guid StepId,
    int Number,
    Guid ParticipantId,
    string ParticipantName,
    Guid ToolId,
    string FunctionName,
    string ArgumentsJson);
