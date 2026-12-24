using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Dara.Measurements.Common;

namespace Dara.Measurements.Servers;

// the servers built together with this program: <artifacts>/<category>/<project>/<configuration>/net10.0/. Commit is
// empty when the build does not know it, Hash covers every Dara*.dll of the servers and of this program, so a changed
// and rebuilt code is noticed also when its commit stayed the same
public sealed record ServerBuild(string Api, string Storage, string Migration, string Configuration, string Commit, string Hash)
{
    public static ServerBuild Find()
    {
        var own = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var framework = own.Name;
        var configuration = own.Parent!.Name;
        var artifacts = own.Parent.Parent!.Parent!.Parent!.FullName;

        var api = Program("Api", "Dara.Api");
        var storage = Program("Api", "Dara.Storage.Api");
        var migration = Program("tools", "Dara.MigrationService");
        var commit = FileVersionInfo.GetVersionInfo(Path.ChangeExtension(api, ".dll")).ProductVersion?.Split('+', 2) is [_, var hash] ? hash : "";
        return new ServerBuild(api, storage, migration, configuration, commit,
            HashOf([Path.GetDirectoryName(api)!, Path.GetDirectoryName(storage)!, Path.GetDirectoryName(migration)!, own.FullName]));

        string Program(string category, string name)
        {
            var folder = Path.Combine(artifacts, category, name, configuration, framework);
            var file = Path.Combine(folder, name + ".exe");
            if (!File.Exists(file))
                throw new Refusal($"{file} is missing, build the whole solution with the same configuration first");

            // the settings and the secrets of a developer would change the measured server without a trace in the series
            foreach (var env in new[] { ".env", "src.env" })
                if (File.Exists(Path.Combine(folder, env)))
                    throw new Refusal($"{env} lies next to {name}: measure a build of a clean export of the repository, README.md has the commands");

            return file;
        }
    }

    private static string HashOf(IEnumerable<string> folders)
    {
        var text = new StringBuilder();
        foreach (var folder in folders)
            foreach (var file in Directory.EnumerateFiles(folder, "Dara*.dll", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                text.Append(Path.GetRelativePath(folder, file)).Append(' ').Append(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))).Append('\n');

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }
}
