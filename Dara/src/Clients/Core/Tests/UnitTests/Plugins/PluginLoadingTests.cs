using Dara.Clients.Core.Plugins;
using Dara.Server.Modules.Plugins.IntegrationTests;
using Dara.Shared.Contracts.Plugins;

namespace Dara.Clients.Core.UnitTests.Plugins;

// a release compiled in the test, loaded into its own context and checked function by function
public class PluginLoadingTests
{
    private const string Source = """
        namespace Sample.Plugin;
        public class Tools
        {
            public string Echo(string text) => text;
            public void Twice(int a) { }
            public void Twice(string a) { }
        }
        public abstract class Base { public void Run() { } }
        public class NoDefault { public NoDefault(int x) { } public void Run() { } }
        internal class Hidden { public void Run() { } }
        """;

    private static readonly byte[] Release = TestAssemblies.Compile(Source);

    [Fact]
    public void ReleaseIsLoadedIntoItsOwnCollectibleContext()
    {
        var context = PluginLoadContext.LoadRelease(PluginFileStore.Hash(Release), Release);
        try
        {
            Assert.True(context.IsCollectible);
            Assert.Equal("Sample.Plugin", context.Assembly.GetName().Name);
            Assert.NotSame(System.Runtime.Loader.AssemblyLoadContext.Default, System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(context.Assembly));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void SameReleaseLoadsTwiceSideBySide()
    {
        var first = PluginLoadContext.LoadRelease(PluginFileStore.Hash(Release), Release);
        var second = PluginLoadContext.LoadRelease(PluginFileStore.Hash(Release), Release);
        try
        {
            Assert.NotSame(first.Assembly.GetType("Sample.Plugin.Tools"), second.Assembly.GetType("Sample.Plugin.Tools"));
        }
        finally
        {
            first.Unload();
            second.Unload();
        }
    }

    [Fact]
    public void BrokenImageIsNotLoaded()
    {
        byte[] broken = [0x4d, 0x5a, 1, 2, 3];

        Assert.Throws<BadImageFormatException>(() => PluginLoadContext.LoadRelease(PluginFileStore.Hash(broken), broken));
    }

    [Fact]
    public void FunctionResolvesToItsOnlyPublicMethod()
    {
        var context = PluginLoadContext.LoadRelease(PluginFileStore.Hash(Release), Release);
        try
        {
            var resolved = FunctionResolver.Resolve(context.Assembly, Function("Sample.Plugin.Tools", "Echo"), out var problem);

            Assert.Null(problem);
            Assert.Equal("Echo", resolved!.Value.Method.Name);
            Assert.Equal("echo", resolved.Value.Method.Invoke(Activator.CreateInstance(resolved.Value.Type), ["echo"]));
        }
        finally
        {
            context.Unload();
        }
    }

    [Theory]
    [InlineData("Sample.Plugin.Tools", "Twice")]
    [InlineData("Sample.Plugin.Tools", "Missing")]
    [InlineData("Sample.Plugin.Tools", "ToString")]
    [InlineData("Sample.Plugin.Base", "Run")]
    [InlineData("Sample.Plugin.NoDefault", "Run")]
    [InlineData("Sample.Plugin.Hidden", "Run")]
    [InlineData("Sample.Plugin.Gone", "Run")]
    public void FunctionThatTheServerWouldNotReadIsRefused(string typeName, string methodName)
    {
        var context = PluginLoadContext.LoadRelease(PluginFileStore.Hash(Release), Release);
        try
        {
            Assert.Null(FunctionResolver.Resolve(context.Assembly, Function(typeName, methodName), out var problem));
            Assert.NotNull(problem);
        }
        finally
        {
            context.Unload();
        }
    }

    [Theory]
    [InlineData("Sample.Plugin.Tools", "Echo", "Tools.Echo")]
    [InlineData("Tools", "Echo", "Tools.Echo")]
    [InlineData("Sample.Plugin.Outer+Inner", "Run", "Inner.Run")]
    public void FunctionNameIsTheShortTypeNameAndTheMethod(string typeName, string methodName, string expected)
    {
        Assert.Equal(expected, FunctionResolver.FunctionName(Function(typeName, methodName)));
    }

    private static ClientFunctionDto Function(string typeName, string methodName)
    {
        return new ClientFunctionDto(Guid.NewGuid(), typeName, methodName, []);
    }
}
