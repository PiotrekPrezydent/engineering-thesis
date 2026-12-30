namespace Dara.DevTools.Plugins;

// the build of a plugin in artifacts/plugins/<plugin>/<configuration>/<framework>/<plugin>.dll
public sealed record PluginBuild(string Name, string DllPath);
