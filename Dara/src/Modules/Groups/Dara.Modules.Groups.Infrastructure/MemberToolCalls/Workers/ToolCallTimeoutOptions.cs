namespace Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;

// from Modules:Groups:ToolCalls; the limit counts from the creation of the call, a device gives no sign that it started
public record ToolCallTimeoutOptions
{
    // the client library stops a method after 285 s (ToolCallTimeout of its options), so a longer limit here needs a
    // longer one there too
    public TimeSpan ResultTimeout { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(15);
}
