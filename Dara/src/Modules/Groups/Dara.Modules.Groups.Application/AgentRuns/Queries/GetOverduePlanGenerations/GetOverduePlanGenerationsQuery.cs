using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetOverduePlanGenerations;

// for the timeout worker: runs without a plan started before the limit
internal record GetOverduePlanGenerationsQuery(DateTime StartedBefore) : IQuery<List<OverduePlanGenerationDto>>;
