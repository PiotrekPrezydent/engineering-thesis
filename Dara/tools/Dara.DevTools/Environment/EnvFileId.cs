namespace Dara.DevTools.Environment;

// the three .env files of a local run
public enum EnvFileId
{
    // Dara/.env: docker compose and the slots of the agent run tests
    Compose,
    // Dara/src/.env: Dara.Api and Dara.Storage.Api, read by Dara.MigrationService too
    Server,
    // Dara/tools/Dara.MigrationService/.env: the seed
    Migrations
}
