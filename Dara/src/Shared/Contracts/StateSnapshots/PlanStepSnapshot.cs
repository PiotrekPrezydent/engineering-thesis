namespace Dara.Shared.Contracts.StateSnapshots;

// a step of the plan as the model wrote it: the device and the function the run saw, the arguments as one json object
// with {{result:N}} for results of earlier steps
public record PlanStepSnapshot(Guid StepId, int Number, Guid ParticipantId, string ParticipantName, Guid ToolId, string FunctionName, string ArgumentsJson);
