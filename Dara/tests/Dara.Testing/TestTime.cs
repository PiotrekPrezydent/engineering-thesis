namespace Dara.Testing;

// the time a test gives the domain; a test about time moves from it instead of reading the clock
public static class TestTime
{
    public static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
}
