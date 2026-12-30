namespace Dara.Clients.Sdk.UnitTests.Plugins;

public class Sample
{
    public string Dim(int level, string room, int fade = 5, Shade shade = Shade.Cold) => $"{level} {room} {fade} {shade}";

    public string Types(Guid id, DateOnly day, TimeOnly time, DateTimeOffset at, Uri link, double ratio, bool on, long big) => "";

    public void Schedule(TimeOnly at, string? note = null, CancellationToken cancellationToken = default) { }

    public void Required(int value, int? maybe) { }
}
