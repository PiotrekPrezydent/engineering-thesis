using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Schema;

// one compiled access path of a role, a row of the stored schema: Steps is its json, Text the readable form (for a
// person reading the database: "Groups.Group#owner Groups.Member > Groups.Member =Identity.Client > self")
public class SchemaPath : Entity
{
    public Guid Id { get; private set; }
    public string RoleCode { get; private set; }
    public string EntityType { get; private set; }
    public int Number { get; private set; }
    public string Text { get; private set; }
    public string Steps { get; private set; }

    private SchemaPath() { }

    internal static SchemaPath Of(string roleCode, string entityType, int number, AccessPath path)
    {
        return new SchemaPath
        {
            Id = Guid.NewGuid(),
            RoleCode = roleCode,
            EntityType = entityType,
            Number = number,
            Text = path.Text,
            Steps = path.ToJson()
        };
    }
}
