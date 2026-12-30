namespace Dara.BuildingBlocks.UnitTests.DataAccess;

// what a command handler changed; stored in the same SaveChanges as ProcessedDate of the command
public class Effect
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
}
