namespace Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;

// from Modules:Groups:ToolCalls; the limit counts from the creation of the call, a device gives no sign that it started
public record ToolCallTimeoutOptions
{
    // raise it when functions of plugins run longer
    public TimeSpan ResultTimeout { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(15);
}
