namespace Dara.DevTools.Environment;

// the three .env files, read once per command
public sealed record EnvFileSet(EnvFile Compose, EnvFile Server, EnvFile Migrations)
{
    public EnvFile this[EnvFileId id] => id switch
    {
        EnvFileId.Compose => Compose,
        EnvFileId.Server => Server,
        _ => Migrations
    };

    public IReadOnlyList<EnvFile> All => [Compose, Server, Migrations];

    public static EnvFileSet Read(DevPaths paths)
    {
        return new EnvFileSet(
            EnvFile.Read(paths.ComposeEnvFile, paths.Show(paths.ComposeEnvFile)),
            EnvFile.Read(paths.ServerEnvFile, paths.Show(paths.ServerEnvFile)),
            EnvFile.Read(paths.MigrationsEnvFile, paths.Show(paths.MigrationsEnvFile)));
    }
}
