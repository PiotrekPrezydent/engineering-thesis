namespace Dara.Api.Common.Seeding;

// runs a valid plan level by level: each value is read with the ids of the keys before it, its handler creates it and
// the id goes to its key; after each level waitForModules lets the modules take the events of that level
public sealed class SeedRunner
{
    private readonly IConfiguration _configuration;
    private readonly ILogger _logger;

    public SeedRunner(IConfiguration configuration, ILogger logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    // the ids of every key
    public async Task<IReadOnlyDictionary<string, Guid>> RunAsync(SeedPlan plan, IServiceProvider services, Func<CancellationToken, Task> waitForModules,
        CancellationToken cancellationToken)
    {
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var values = new Dictionary<string, IManifestType>(StringComparer.Ordinal);
        var reader = plan.Reader(_configuration, key => ids[key]);
        var context = new SeedContext(values);

        for (var index = 0; index < plan.Levels.Count; index++)
        {
            foreach (var declaration in plan.Levels[index])
            {
                var value = reader.Read(declaration.Value, declaration.Type.Type);
                try
                {
                    ids[declaration.Key] = await declaration.Type.HandleAsync(services, value, context, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    throw new SeedException($"seed of {plan.KeyPrefix}{declaration.Key} ({declaration.Type.Section}, {declaration.File}) failed: {exception.Message}", exception);
                }

                values[declaration.Key] = value;
            }

            await waitForModules(cancellationToken);
            _logger.LogInformation("Seed level {Level} of {Levels}: {Keys}", index + 1, plan.Levels.Count,
                string.Join(", ", plan.Levels[index].GroupBy(d => d.Type.Section).Select(g => $"{g.Key} {g.Count()}")));
        }

        return ids;
    }
}
