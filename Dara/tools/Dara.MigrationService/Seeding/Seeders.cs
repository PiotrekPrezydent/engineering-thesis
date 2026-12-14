namespace Dara.MigrationService.Seeding;

// the seed data --seed knows
public static class Seeders
{
    public static IReadOnlyList<ISeeder> All { get; } = [new DevSeeder()];

    public static ISeeder? Find(string name) => All.FirstOrDefault(s => s.Name == name);

    public static void Run(ISeeder seeder, SeedDatabase database)
    {
        seeder.SeedUsers(database);
        seeder.SeedClients(database);
        seeder.SeedAgents(database);
        seeder.SeedPlugins(database);
        seeder.SeedGroups(database);
    }
}
