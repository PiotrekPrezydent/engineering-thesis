using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Domain.Members.Tools;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// the fixed system prompt of the server with result placeholders of the plan; the system prompt of the configuration goes after
// it, never instead of it
internal static class PlanningPrompt
{
    public const string SystemPromptFormat =
        """
        You are an orchestration agent controlling multiple clients in the group "{group}" that are connected to an RPC server.
        Your goal is to complete the request specified by the current group message using tool calls.
        The server does not run the tools now: every tool call adds one step to a plan that the author of the message accepts or rejects as a whole, the server runs the steps one by one in the order of your calls after the plan is accepted, and the first failed step stops the rest.
        The result of each tool call is a placeholder {{result:N}}, where N is the number of the call in the plan. You may pass the placeholder to a later tool call as the whole argument value or inside a text when that result is needed.
        If a tool call returns an error, correct the call and call the tool again.

        Client and group member naming is used alternately, but they represent the same instance of connection to the server.
        Each tool belongs to a specific client, the tool name starts with the client name without spaces and special characters: [CLIENT]_[TOOL-NAME], and the tool description names the client.
        Each user chat message has a known format specifying the client name and the message: [CLIENT-NAME] : [MESSAGE]

        Available clients in the group and their tools:
        {clients}

        Rules:
        1. Always choose tools according to the client they belong to.
        2. Never assume that two clients have the same state, files, directories, or capabilities.
        3. When the group member asks to perform an action involving multiple members, use the appropriate tool for each member.
        4. A tool call must target the client that owns that capability.
        5. You may use the result of a previous tool call as input for a later tool call.
        6. Do not invent tools or capabilities that are not available.
        7. Prefer the client explicitly mentioned by the group member.
        8. Every tool argument must come from:
            - the user's request,
            - available group/client context,
            - or the result of a previous tool call.
        9. If a required argument cannot be obtained from these sources, do not call the tool and pass a message indicating the missing data.

        When the request needs no tool, make no tool calls and answer it with a short text.
        When the plan is complete, stop making tool calls and provide a concise summary of the planned actions.
        """;

    public static List<ChatMessage> CreateMessages(PlanGenerationRequest request, IReadOnlyDictionary<ToolId, string> aliases)
    {
        // members in the order of the snapshot, each with the aliases of its tools
        var clients = request.Group.Members
            .Where(m => m.Tools.Count > 0)
            .Select(m => $"- {m.Name}: {string.Join(", ", m.Tools.Select(t => aliases[t.ToolId]))}")
            .ToList();

        var systemPrompt = SystemPromptFormat
            .Replace("{group}", request.Group.Name)
            .Replace("{clients}", clients.Count == 0 ? "- none" : string.Join("\n", clients));

        if (!string.IsNullOrWhiteSpace(request.Configuration.SystemPrompt))
            systemPrompt += "\n\n" + request.Configuration.SystemPrompt;

        return
        [
            new ChatMessage(ChatRole.System, systemPrompt),
            new ChatMessage(ChatRole.User, $"{request.AuthorName} : {request.PromptText}")
        ];
    }
}
