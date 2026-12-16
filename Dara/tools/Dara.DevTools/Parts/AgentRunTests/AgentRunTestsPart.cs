using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.AgentRunTests;

// the agent run scenarios against real model providers (Dara.Modules.Groups.AgentRunTests): explicit tests, so the
// ordinary dotnet test of the solution skips them and this is the one way to the paid calls of a model. No other part,
// the module runs in memory. The tests read the slots AgentTests__Provider{1,2,3}__* of Dara/.env themselves (a
// variable of the process wins); the tool only says when every slot is empty, so every scenario will be skipped. Its
// exit code is the result
public sealed class AgentRunTestsPart : IPart
{
    public string Name => PartCatalog.AgentTests;
    public PartKind Kind => PartKind.Job;
    public IReadOnlyList<string> DependsOn => [];

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return EnvKeys.AgentTestApiKeys.Select(k => new EnvRequirement(EnvFileId.Compose, k, Optional: true)).ToList();
    }

    // from the folder of the solution: its global.json runs the tests on Microsoft.Testing.Platform
    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        return Task.FromResult<PartLaunch?>(new PartLaunch("dotnet",
            ["test", "--project", context.Paths.AgentRunTestsProject, "--explicit", "only"], context.Paths.Root, LaunchMode.Background));
    }

    public Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        return Task.FromResult(HealthStates.OfJob(context.Supervisor.Entry(Name), process));
    }
}
