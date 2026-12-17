namespace Dara.DevTools.Environment;

// a key a part needs (or, optional, may use) in one of the three .env files
public sealed record EnvRequirement(EnvFileId File, string Key, bool Optional = false);
