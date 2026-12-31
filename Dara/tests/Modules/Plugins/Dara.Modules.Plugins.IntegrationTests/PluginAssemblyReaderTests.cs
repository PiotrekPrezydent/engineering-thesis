using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Types;
using Dara.Modules.Plugins.Infrastructure.Releases;

namespace Dara.Modules.Plugins.IntegrationTests;

// plugins compiled in the test and read without running them
public class PluginAssemblyReaderTests
{
    private const string Usings = """
        using System;
        using System.ComponentModel;
        using System.ComponentModel.DataAnnotations;
        using System.Threading;
        using System.Threading.Tasks;

        """;

    private const string FilesPlugin = Usings + """
        namespace Sample.Plugin;

        public enum Color { Red, Green = 5, Blue = 2 }

        public class Files
        {
            [Description("Saves text to a file")]
            public Task<bool> Save(
                [Description("Where to save")] [RegularExpression("^[a-z/]+$")] string path,
                [StringLength(100, MinimumLength = 1)] string content,
                bool overwrite = false,
                CancellationToken cancellationToken = default) => Task.FromResult(true);

            public string? Find(string? name = null, Guid? id = null, Color color = Color.Green, Color? maybe = null, int? count = 3) => null;

            public void Dim(
                [Range(0, 10)] int level,
                [Range(0.5, 2.5)] double speed,
                [AllowedValues("low", "high")] string mode = "low",
                decimal price = 1.5m,
                DateTime when = default,
                [Range(0, 10, MinimumIsExclusive = true)] long step = 5,
                [Range(typeof(decimal), "0.01", "99.99")] decimal cost = 1) { }

            public ValueTask<int?> Count() => default;

            public override string ToString() => "files";

            public string Label { get; set; } = "";
        }

        public static class Helpers { public static void Run() { } }

        internal class Hidden { public void Run() { } }

        public class NeedsArgument { public NeedsArgument(int x) { } public void Run() { } }
        """;

    private static readonly MetadataPluginAssemblyReader Reader = new();

    private static AssemblyContents ReadContents(string source)
    {
        return Assert.IsType<AssemblyRead>(Reader.Read(TestAssemblies.Compile(source))).Contents;
    }

    private static IReadOnlyList<string> ReadProblems(string source)
    {
        return Assert.IsType<AssemblyRejected>(Reader.Read(TestAssemblies.Compile(source))).Problems;
    }

    private static string Source(string members)
    {
        return Usings + "namespace Sample.Plugin;\n" + members;
    }

    [Fact]
    public void HashAndMethodsOfPublicClassesWithAnEmptyConstructorAreRead()
    {
        var bytes = TestAssemblies.Compile(FilesPlugin);

        var contents = Assert.IsType<AssemblyRead>(Reader.Read(bytes)).Contents;

        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), contents.Hash);
        Assert.Equal(["Files.Save", "Files.Find", "Files.Dim", "Files.Count"], contents.Methods.Select(m => m.Key));
        Assert.All(contents.Methods, m => Assert.Equal("Sample.Plugin.Files", m.TypeFullName));
    }

    [Fact]
    public void TaskResultAndConstraintsAreMappedAndCancellationTokenIsLeftOut()
    {
        var save = ReadContents(FilesPlugin).Methods.Single(m => m.Key == "Files.Save");

        Assert.Equal(["path", "content", "overwrite"], save.Parameters.Select(p => p.Name));
        Assert.Equal(new StringType { Pattern = "^[a-z/]+$" }, save.FindParameter("path")!.Type);
        Assert.True(save.FindParameter("path")!.IsRequired);
        Assert.Equal(new StringType { MinLength = 1, MaxLength = 100 }, save.FindParameter("content")!.Type);
        var overwrite = save.FindParameter("overwrite")!;
        Assert.Equal(new BooleanType(), overwrite.Type);
        Assert.False(overwrite.IsRequired);
        Assert.Equal("false", overwrite.DefaultJson);
        Assert.Equal(new BooleanType(), save.ReturnType);
    }

    [Fact]
    public void DescriptionSaysWhatMayBeNullTheNamesOfAnEnumAndTheDefaults()
    {
        var find = ReadContents(FilesPlugin).Methods.Single(m => m.Key == "Files.Find");

        Assert.Equal(new StringType { IsNullable = true }, find.ReturnType);
        Assert.Equal(new StringType { IsNullable = true }, find.FindParameter("name")!.Type);
        Assert.Equal("null", find.FindParameter("name")!.DefaultJson);
        Assert.Equal(new StringType { Format = "uuid", IsNullable = true }, find.FindParameter("id")!.Type);
        var color = Assert.IsType<StringType>(find.FindParameter("color")!.Type);
        Assert.Equal(["Red", "Blue", "Green"], color.Enum!);
        Assert.False(color.IsNullable);
        Assert.Equal("\"Green\"", find.FindParameter("color")!.DefaultJson);
        Assert.True(find.FindParameter("maybe")!.Type.IsNullable);
        Assert.Equal(new IntegerType { IsNullable = true }, find.FindParameter("count")!.Type);
        Assert.Equal("3", find.FindParameter("count")!.DefaultJson);
    }

    [Fact]
    public void RangeAndAllowedValuesAttributesGoIntoTheDescription()
    {
        var dim = ReadContents(FilesPlugin).Methods.Single(m => m.Key == "Files.Dim");

        Assert.Equal(new IntegerType { Minimum = 0, Maximum = 10 }, dim.FindParameter("level")!.Type);
        Assert.Equal(new NumberType { Minimum = 0.5m, Maximum = 2.5m }, dim.FindParameter("speed")!.Type);
        Assert.Equal(["low", "high"], Assert.IsType<StringType>(dim.FindParameter("mode")!.Type).Enum!);
        Assert.Equal(new IntegerType { Minimum = 1, Maximum = 10 }, dim.FindParameter("step")!.Type);
        Assert.Equal(new NumberType { Minimum = 0.01m, Maximum = 99.99m }, dim.FindParameter("cost")!.Type);
    }

    [Fact]
    public void LimitsOfTextAndOfWholeNumbersGoIntoTheDescription()
    {
        var put = Assert.Single(ReadContents(Source("""
            public class Data
            {
                public void Put([MinLength(2)] string atLeast, [MaxLength(5)] string atMost, [Length(2, 5)] string between,
                    [EmailAddress] string mail, [Url] string page, [Range(0, 10, MaximumIsExclusive = true)] int below, [Range(0.5, 2.5)] int whole) { }
            }
            """)).Methods);

        Assert.Equal(new StringType { MinLength = 2 }, put.FindParameter("atLeast")!.Type);
        Assert.Equal(new StringType { MaxLength = 5 }, put.FindParameter("atMost")!.Type);
        Assert.Equal(new StringType { MinLength = 2, MaxLength = 5 }, put.FindParameter("between")!.Type);
        Assert.Equal(new StringType { Format = "email" }, put.FindParameter("mail")!.Type);
        Assert.Equal(new StringType { Format = "uri" }, put.FindParameter("page")!.Type);
        Assert.Equal(new IntegerType { Minimum = 0, Maximum = 9 }, put.FindParameter("below")!.Type);
        Assert.Equal(new IntegerType { Minimum = 1, Maximum = 2 }, put.FindParameter("whole")!.Type);
    }

    [Fact]
    public void DefaultValueAttributeWinsOverTheDefaultOfTheParameter()
    {
        var put = Assert.Single(ReadContents(Source("public class Data { public void Put([DefaultValue(7)] int count, [DefaultValue(8)] int size = 3) { } }")).Methods);

        Assert.Equal(["7", "8"], put.Parameters.Select(p => p.DefaultJson));
        Assert.All(put.Parameters, p => Assert.False(p.IsRequired));
    }

    [Fact]
    public void DefaultsOfTextNumbersAndDatesAreReadAsJson()
    {
        var dim = ReadContents(FilesPlugin).Methods.Single(m => m.Key == "Files.Dim");

        Assert.Equal("\"low\"", dim.FindParameter("mode")!.DefaultJson);
        Assert.Equal("1.5", dim.FindParameter("price")!.DefaultJson);
        Assert.Equal("5", dim.FindParameter("step")!.DefaultJson);
        Assert.Equal(new StringType { Format = "date-time" }, dim.FindParameter("when")!.Type);
        Assert.Equal("\"0001-01-01T00:00:00\"", dim.FindParameter("when")!.DefaultJson);
    }

    [Fact]
    public void MethodWithoutAResultHasNoResultType()
    {
        Assert.Null(ReadContents(FilesPlugin).Methods.Single(m => m.Key == "Files.Dim").ReturnType);
    }

    [Fact]
    public void ValueTaskOfNullableIntegerIsNullableResult()
    {
        var count = ReadContents(FilesPlugin).Methods.Single(m => m.Key == "Files.Count");

        Assert.Equal(new IntegerType { IsNullable = true }, count.ReturnType);
        Assert.Empty(count.Parameters);
    }

    [Fact]
    public void OverloadsAreRejected()
    {
        var problems = ReadProblems(Source("public class Files { public void Save(string a) { } public void Save(string a, int b) { } }"));

        Assert.Contains(problems, p => p.StartsWith("Files.Save: overloads"));
    }

    [Fact]
    public void ReferenceOutsideDotNetIsRejected()
    {
        var helper = TestAssemblies.Compile("namespace Sample.Helper; public class Point { }", "Sample.Helper");
        var plugin = TestAssemblies.Compile(Source("public class Moves { public void Move(Sample.Helper.Point point) { } }"), "Sample.Plugin", helper);

        var problems = Assert.IsType<AssemblyRejected>(Reader.Read(plugin)).Problems;

        Assert.Contains(problems, p => p.StartsWith("reference outside .NET: Sample.Helper"));
    }

    [Theory]
    [InlineData("public class Item { public string Name { get; set; } = \"\"; } public class Items { public void Add(Item item) { } }", "Items.Add(item): type Sample.Plugin.Item is not supported")]
    [InlineData("[Flags] public enum Days { Mon = 1, Tue = 2 } public class Plan { public void Set(Days days) { } }", "Plan.Set(days): [Flags] enum Days is not supported")]
    [InlineData("public class Timer { public void Wait(TimeSpan time) { } }", "Timer.Wait(time): type System.TimeSpan is not supported")]
    [InlineData("public class Data { public void Put(object value) { } }", "Data.Put(value): type System.Object is not supported")]
    [InlineData("public class Data { public void Put(int[] values) { } }", "Data.Put(values): type System.Int32[] is not supported")]
    [InlineData("public class Data { public void Put(uint value) { } }", "Data.Put(value): type System.UInt32 is not supported")]
    [InlineData("public class Data { public void Put(ref int value) { } }", "Data.Put(value): ref, out and in parameters are not supported")]
    [InlineData("public class Data { public void Put<T>(T value) { } }", "Data.Put: generic methods are not supported")]
    [InlineData("public class Data { public TimeSpan Get() => default; }", "Data.Get result: type System.TimeSpan is not supported")]
    [InlineData("public class Data { public void Put([Range(1, 5)] string value) { } }", "Data.Put(value): [Range] does not fit this type")]
    [InlineData("public class Data { public void Put([RegularExpression(\"[a-\")] string value) { } }", "Data.Put(value): [RegularExpression] [a- is not a valid regular expression")]
    [InlineData("public class Data { public void Put([Range(1, 10)] int value = 0) { } }", "Data.Put(value): default value 0 must be at least 1")]
    [InlineData("public class Data { public void Put(double value = double.NaN) { } }", "Data.Put(value): default value NaN is not valid json")]
    [InlineData("public class Data { public void Put(float value = float.PositiveInfinity) { } }", "Data.Put(value): default value Infinity is not valid json")]
    [InlineData("public class Data { public void Put([AllowedValues(1, 2)] string value) { } }", "Data.Put(value): [AllowedValues] must list text values")]
    public void UnsupportedSignaturesAreRejectedWithProblems(string members, string problem)
    {
        Assert.Contains(ReadProblems(Source(members)), p => p.StartsWith(problem, StringComparison.Ordinal));
    }

    [Fact]
    public void FileWithoutMethodsIsRejected()
    {
        var problems = ReadProblems(Source("internal class Hidden { public void Run() { } }"));

        Assert.Contains(problems, p => p.StartsWith("the file has no methods"));
    }

    [Fact]
    public void FileThatIsNotAnAssemblyIsRejected()
    {
        var problems = Assert.IsType<AssemblyRejected>(Reader.Read("hello"u8.ToArray())).Problems;

        Assert.StartsWith("the file is not a .NET assembly", Assert.Single(problems));
    }

    [Fact]
    public void AssemblyNamedLikeDotNetIsRejected()
    {
        var bytes = TestAssemblies.Compile(Source("public class Data { public void Run() { } }"), "System.Collections");

        Assert.Equal(["assembly name System.Collections is a name of .NET"], Assert.IsType<AssemblyRejected>(Reader.Read(bytes)).Problems);
    }
}
