using Dara.Api.Problems;
using Dara.BuildingBlocks.Application.Outbound;
using Dara.BuildingBlocks.Infrastructure.Refusals;
using Dara.Contracts.Errors;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;

namespace Dara.Api.Extensions;

// refusals as ProblemDetails (with traceId, which asp.net core adds itself): one map of the refusals of every module
// and one handler of the exceptions of the modules
public static class ProblemsExtensions
{
    public static WebApplicationBuilder AddDaraProblems(this WebApplicationBuilder builder)
    {
        builder.Services.AddProblemDetails();

        var map = new RefusalMap()
            .Exception<OutboundAddressRefusedException>(RefusalKind.Invalid, CommonErrorCodes.AddressNotAllowed);
        IdentityRefusals.Add(map);
        AuthorizationRefusals.Add(map);
        GroupsRefusals.Add(map);
        PluginsRefusals.Add(map);
        builder.Services.AddSingleton(map);
        builder.Services.AddExceptionHandler<DomainExceptionHandler>();

        return builder;
    }
}
