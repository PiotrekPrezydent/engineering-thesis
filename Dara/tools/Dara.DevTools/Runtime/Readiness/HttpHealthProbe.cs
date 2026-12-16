namespace Dara.DevTools.Runtime.Readiness;

// GET <address>/health of Dara.Api: the body is the state alone (Healthy, Degraded, Unhealthy), the numbers stay in the
// logs of the host; Unknown when nothing answers in time
public static class HttpHealthProbe
{
    public const string Path = "/health";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    public static async Task<HealthState> ProbeAsync(Uri address, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await Http.GetAsync(new Uri(address, Path), cancellationToken);
            var body = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();
            return Enum.TryParse<HealthState>(body, ignoreCase: true, out var state) && state is HealthState.Healthy or HealthState.Degraded or HealthState.Unhealthy
                ? state
                : HealthState.Unknown;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return HealthState.Unknown;
        }
    }
}
