using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Infrastructure.Releases;
using static Dara.Modules.Plugins.IntegrationTests.HandmadeAssembly;

namespace Dara.Modules.Plugins.IntegrationTests;

// any account can upload a file, and one that is read without end or overflows the stack would end the server for all of
// them. Without the check such a test does not fail, it ends the whole run of the tests
public class PluginAssemblyShapeTests
{
    private const string EndlessTypes = "types lead to themselves or are nested deeper than 100 times";
    private const string Broken = "the file cannot be read, its metadata is broken";

    private static readonly MetadataPluginAssemblyReader Reader = new();

    // the other tests here change one part of this file
    [Fact]
    public async Task HandmadeFileIsReadLikeAnyOther()
    {
        var read = Assert.IsType<AssemblyRead>(await ReadAsync(new HandmadeAssembly()));

        Assert.Equal("Do", Assert.Single(read.Contents.Methods).Name);
    }

    [Fact]
    public async Task ClassThatIsItsOwnBaseIsRejected()
    {
        await ShouldBeRejectedAsync(new HandmadeAssembly { PluginBase = Plugin }, EndlessTypes);
    }

    [Fact]
    public async Task ClassesThatAreBasesOfEachOtherAreRejected()
    {
        await ShouldBeRejectedAsync(new HandmadeAssembly { PluginBase = Second, SecondBase = Plugin }, EndlessTypes);
    }

    // Plugin : Second<int>, Second<T> : Second<Second<T>>, so every base is a new type
    [Fact]
    public async Task GenericBaseThatGrowsIsRejected()
    {
        var file = new HandmadeAssembly { SecondIsGeneric = true };
        file.PluginBase = file.Specification(GenericInstance, Class, Token(Second), 1, Int);
        file.SecondBase = file.Specification(GenericInstance, Class, Token(Second), 1, GenericInstance, Class, Token(Second), 1, TypeParameter, 0);

        await ShouldBeRejectedAsync(file, EndlessTypes);
    }

    // Second<T> : T, so the base of Second<Plugin> is Plugin again
    [Fact]
    public async Task TypeParameterAsABaseIsRejected()
    {
        var file = new HandmadeAssembly { SecondIsGeneric = true };
        file.PluginBase = file.Specification(GenericInstance, Class, Token(Second), 1, Class, Token(Plugin));
        file.SecondBase = file.Specification(TypeParameter, 0);

        await ShouldBeRejectedAsync(file, Broken);
    }

    // the base is a class of this file under a second name
    [Fact]
    public async Task ReferenceToATypeOfTheFileItselfIsRejected()
    {
        var file = new HandmadeAssembly();
        file.PluginBase = file.Reference(MetadataTokens.EntityHandle(1), "", "Plugin");

        await ShouldBeRejectedAsync(file, Broken);
    }

    [Fact]
    public async Task ClassInsideItselfIsRejected()
    {
        var file = new HandmadeAssembly { SecondIsIn = Second };
        file.SecondBase = file.Object;
        file.SetParameter(Class, Token(Second));

        await ShouldBeRejectedAsync(file, EndlessTypes);
    }

    [Fact]
    public async Task ReferenceInsideItselfIsRejected()
    {
        var file = new HandmadeAssembly();
        var loop = file.Reference(MetadataTokens.TypeReferenceHandle(2), "", "Loop");
        file.SetParameter(Class, Token(loop));

        await ShouldBeRejectedAsync(file, EndlessTypes);
    }

    [Fact]
    public async Task SignatureWithItselfInsideIsRejected()
    {
        var file = new HandmadeAssembly();
        var self = MetadataTokens.TypeSpecificationHandle(1);
        file.Specification(HandmadeAssembly.Array, Modifier, Token(self), Int);
        file.SetParameter(Modifier, Token(self), Int);

        await ShouldBeRejectedAsync(file, EndlessTypes);
    }

    [Theory]
    [InlineData(990, "Plugin.Do(value): type System.Int32[][][]")]
    [InlineData(300_000, "a signature is longer than 1000 bytes")]
    public async Task DepthOfASignatureIsLimited(int depth, string problem)
    {
        var file = new HandmadeAssembly();
        file.SetParameter([.. Enumerable.Repeat(HandmadeAssembly.Array, depth), Int]);

        await ShouldBeRejectedAsync(file, problem);
    }

    // object[] inside object[] and so on
    [Fact]
    public async Task DepthOfTheValueOfAnAttributeIsLimited()
    {
        var value = new BlobBuilder();
        value.WriteUInt16(1);
        for (var i = 0; i < 100_000; i++)
        {
            value.WriteByte(HandmadeAssembly.Array);
            value.WriteByte(BoxedObject);
            value.WriteInt32(1);
        }

        value.WriteByte(Int);
        value.WriteInt32(1);
        value.WriteUInt16(0);

        await ShouldBeRejectedAsync(new HandmadeAssembly { DefaultValue = value }, "an attribute is longer than 10000 bytes");
    }

    [Fact]
    public async Task NumberOfTypesIsLimited()
    {
        var file = new HandmadeAssembly();
        for (var i = 0; i < 50_001; i++)
        {
            file.Reference(file.Object, "", "Other");
        }

        await ShouldBeRejectedAsync(file, "the file has more than 50000 types");
    }

    // 300 classes with the 400 methods of their base each
    [Fact]
    public async Task NumberOfInheritedMethodsIsLimited()
    {
        var methods = string.Concat(Enumerable.Range(0, 400).Select(i => $"public void Do{i}() {{ }} "));
        var classes = string.Concat(Enumerable.Range(0, 300).Select(i => $"public class Data{i} : Base {{ }} "));

        await ShouldBeRejectedAsync(TestAssemblies.Compile($"public abstract class Base {{ {methods} }} {classes}"),
            "the classes of the file have more than 100000 methods");
    }

    // what a compiler writes stays allowed: a generic base, classes in classes, modifiers and pointers to functions
    [Fact]
    public async Task UnusualButCorrectFileIsRead()
    {
        var file = TestAssemblies.Compile("""
            public class Base<T> { public T? Last(T value) => value; }
            public class Middle<T> : Base<T> { public class Inner { public class Deeper { } } }
            public class Data : Middle<int>
            {
                private volatile bool _busy;
                private static void Copy(in System.Guid from, out System.Guid to) => to = from;
                public string Name() => _busy ? nameof(Inner.Deeper) : "";
                internal System.Collections.Generic.Dictionary<string, (int Count, Middle<string[]>.Inner? Inner)[]>? Cache { get; init; }
            }
            """);

        var read = Assert.IsType<AssemblyRead>(await ReadAsync(file));

        Assert.Equal(["Last", "Name"], read.Contents.Methods.Where(m => m.TypeFullName == "Data").Select(m => m.Name).Order());
    }

    private static Task ShouldBeRejectedAsync(HandmadeAssembly file, string problem) => ShouldBeRejectedAsync(file.Build(), problem);

    private static async Task ShouldBeRejectedAsync(byte[] file, string problem)
    {
        var rejected = Assert.IsType<AssemblyRejected>(await ReadAsync(file));

        Assert.StartsWith(problem, Assert.Single(rejected.Problems));
    }

    private static Task<AssemblyReadResult> ReadAsync(HandmadeAssembly file) => ReadAsync(file.Build());

    private static Task<AssemblyReadResult> ReadAsync(byte[] file)
    {
        return Task.Run(() => Reader.Read(file)).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }
}
