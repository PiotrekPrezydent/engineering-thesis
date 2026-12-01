namespace Dara.Shared.Contracts.Orchestration;

// the answer of the client right after it got a step: Accepted when it runs the function, otherwise Reason says why not
// (a function switched off, removed, unknown or with another name)
public record ExecuteStepAck(Guid StepId, bool Accepted, string? Reason);
