namespace Dara.Measurements.Common;

public static class Wait
{
    public static async Task UntilAsync(string what, TimeSpan limit, Func<Task<bool>> condition, CancellationToken cancellationToken,
        TimeSpan? pause = null)
    {
        var end = DateTime.UtcNow + limit;
        while (!await condition())
        {
            if (DateTime.UtcNow > end)
                throw new InvalidOperationException($"no {what} after {limit.TotalSeconds:0} s");

            await Task.Delay(pause ?? TimeSpan.FromMilliseconds(200), cancellationToken);
        }
    }
}
