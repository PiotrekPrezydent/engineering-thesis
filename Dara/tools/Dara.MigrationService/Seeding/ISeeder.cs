namespace Dara.MigrationService.Seeding;

// seed data in C#: --seed <Name> runs one seeder on an empty database after the default seed (ServerAdmin and the
// default file server). A seeder keeps what it made in fields, so a later part refers to an earlier object; the parts
// run in the order of this interface (Seeders.Run) and write through the methods of SeedDatabase
public interface ISeeder
{
    string Name { get; }

    // before anything is written: the problems name the missing variable, never its value; a warning is only logged
    IReadOnlyList<string> ReadSettings(IConfiguration configuration, ILogger logger);

    void SeedUsers(SeedDatabase database);

    void SeedClients(SeedDatabase database);

    // keys of model providers and agent configurations
    void SeedAgents(SeedDatabase database);

    void SeedPlugins(SeedDatabase database);

    void SeedGroups(SeedDatabase database);
}
