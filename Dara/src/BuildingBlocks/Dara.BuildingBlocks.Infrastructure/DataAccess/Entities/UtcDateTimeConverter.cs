using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

// every time in the databases is utc, but datetime2 does not keep the kind: a time read without it goes to the json of
// the api without Z and a client shows it as its local time
public class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            time => time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : time,
            time => DateTime.SpecifyKind(time, DateTimeKind.Utc))
    {
    }
}
