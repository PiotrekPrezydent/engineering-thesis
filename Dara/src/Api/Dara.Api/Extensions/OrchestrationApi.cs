using Dara.Api.Modules.Orchestration;

namespace Dara.Api.Extensions;

// the http endpoints of the orchestration module
public static class OrchestrationApi
{
    public static WebApplication MapOrchestrationApi(this WebApplication app)
    {
        app.MapAgentRunEndpoints();
        return app;
    }
}
