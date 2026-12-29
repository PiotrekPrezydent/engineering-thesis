using System.Globalization;
using System.Text.RegularExpressions;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Domain.Members.Tools;
using Microsoft.Extensions.AI;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// the fixed system prompt of the server: the whole plan in one response with result placeholders, then the answer template; the
// system prompt of the configuration goes after it, never instead of it
internal static partial class PlanningPrompt
{
    public const string SystemPromptFormat =
        """
        You are an orchestration agent controlling multiple clients in the group "{group}" that are connected to the Dara server.
        Your goal is to complete the request specified by the current group message using tool calls.
        The server does not run the tools now: every tool call adds one step to a plan that the author of the message accepts or rejects as a whole, the server runs the steps one by one in the order of your calls after the plan is accepted, and the first failed step stops the rest.
        Plan first, without seeing any result: make all tool calls of the plan in one response, in the order they must run.
        The result of each tool call is a placeholder {{result:N}}, where N is the number of the call in the plan: the first call of the plan is {{result:1}}, the second {{result:2}}, and so on. You may pass the placeholder to a later tool call as the whole argument value or inside a text when that result is needed.
        The server accepts a response with tool calls as a whole or not at all. If any call returns an error, none of the calls of that response is in the plan: correct the calls and send all of them again in one response.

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
            - the time of the message,
            - or the result of a previous tool call.
        9. If a required argument cannot be obtained from these sources, do not call the tool and pass a message indicating the missing data.

        When the request needs no tool, make no tool calls and answer it with a short text.
        When the plan is accepted, make no more tool calls and write the answer for the author of the message as a short text that the server will send after the last step: put {{result:N}} wherever the result of call N belongs, because you will never see the results. Write the answer, not a summary of the plan.

        The message was sent on {time}. Count dates like today or tomorrow from it.
        """;

    public static List<ChatMessage> CreateMessages(PlanGenerationRequest request, IReadOnlyDictionary<ToolId, string> aliases)
    {
        // members in the order of the snapshot, each with the aliases of its tools
        var clients = request.Group.Members
            .Where(m => m.Tools.Count > 0)
            .Select(m => $"- {m.Name}: {string.Join(", ", m.Tools.Select(t => aliases[t.ToolId]))}")
            .ToList();

        // in one pass, so a group named {clients} stays a name
        var systemPrompt = Placeholder().Replace(SystemPromptFormat, m => m.Value switch
        {
            "{group}" => request.Group.Name,
            "{time}" => request.SentAt.ToString("dddd yyyy-MM-dd HH:mm 'UTC'zzz", CultureInfo.InvariantCulture),
            _ => clients.Count == 0 ? "- none" : string.Join("\n", clients)
        });

        if (!string.IsNullOrWhiteSpace(request.Configuration.SystemPrompt))
            systemPrompt += "\n\n" + request.Configuration.SystemPrompt;

        return
        [
            new ChatMessage(ChatRole.System, systemPrompt),
            new ChatMessage(ChatRole.User, $"{request.AuthorName} : {request.PromptText}")
        ];
    }

    [GeneratedRegex(@"\{(group|clients|time)\}")]
    private static partial Regex Placeholder();
}
