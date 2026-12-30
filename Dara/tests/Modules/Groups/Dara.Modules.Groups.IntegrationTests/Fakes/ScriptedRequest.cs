using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.IntegrationTests.Fakes;

// what the scripted model was sent in one round
public record ScriptedRequest(IReadOnlyList<ChatMessage> Messages, IReadOnlyList<AITool> Tools);
