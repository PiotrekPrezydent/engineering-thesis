using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.IntegrationTests.Fakes;

// one answer of the scripted model: calls, a text or an exception, optionally only after the gate opens; an answer already on its way
// comes also when nobody waits for it any more
public record ScriptedRound(IReadOnlyList<(string Tool, string ArgumentsJson)> Calls, string? Text, Exception? Exception, Task? Gate = null, bool OnItsWay = false,
    bool WithoutCallIds = false, bool IsMissing = false, ChatFinishReason? FinishReason = null, UsageDetails? Usage = null);
