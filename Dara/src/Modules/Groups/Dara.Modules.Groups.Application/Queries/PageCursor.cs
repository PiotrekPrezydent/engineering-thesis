using System.Globalization;

namespace Dara.Modules.Groups.Application.Queries;

// where the next page of a list with the newest first starts: the time and the id of the last row of the page before
public sealed record PageCursor(DateTime Time, Guid Id)
{
    // a text that is not a cursor gives none, so the list starts from the newest row
    public static PageCursor? Parse(string? text)
    {
        var parts = text?.Split('_');
        if (parts is not [var ticks, var id]
            || !long.TryParse(ticks, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || value > DateTime.MaxValue.Ticks
            || !Guid.TryParse(id, out var rowId))
            return null;

        return new PageCursor(new DateTime(value, DateTimeKind.Utc), rowId);
    }

    public override string ToString() => $"{Time.Ticks.ToString(CultureInfo.InvariantCulture)}_{Id:N}";
}
