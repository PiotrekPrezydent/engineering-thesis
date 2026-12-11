using Dara.Api.Modules.Authorization;
using Dara.Api.Modules.Groups;
using Dara.Api.Modules.Identity;
using Dara.Api.Modules.Plugins;
using Dara.Api.Problems;

namespace Dara.Api.Extensions;

// refusals as ProblemDetails (with traceId, which asp.net core adds itself): one map of the refusals of every module
// and one handler of the exceptions of the modules
public static class ProblemsExtensions
{
    public static WebApplicationBuilder AddDaraProblems(this WebApplicationBuilder builder)
    {
        builder.Services.AddProblemDetails();

        var map = new ProblemMap();
        IdentityProblems.Add(map);
        AuthorizationProblems.Add(map);
        GroupsProblems.Add(map);
        PluginsProblems.Add(map);
        builder.Services.AddSingleton(map);
        builder.Services.AddExceptionHandler<DomainExceptionHandler>();

        return builder;
    }
}
