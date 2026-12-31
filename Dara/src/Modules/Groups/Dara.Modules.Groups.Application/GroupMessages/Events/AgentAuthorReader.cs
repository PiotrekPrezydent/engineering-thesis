using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Events;

internal static class AgentAuthorReader
{
    // the agent as the author of a trace: the model the run started with
    public static async Task<AgentAuthor> GetAgentAuthorAsync(this IReadModel readModel, AgentRunId runId)
    {
        var configuration = await readModel.Query<AgentRun>().Where(r => r.Id == runId).Select(r => r.Configuration).SingleAsync();
        return new AgentAuthor(configuration.ProviderName, configuration.ModelName);
    }
}
