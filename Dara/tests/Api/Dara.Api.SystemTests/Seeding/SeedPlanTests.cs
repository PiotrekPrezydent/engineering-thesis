using Dara.Api.Common.Seeding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Api.SystemTests.Seeding;

// the engine of the seed without a host: a folder in a temp directory, types and handlers of the tests
public class SeedPlanTests : IDisposable
{
    private const string Secret = "secret-value-never-logged";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "seed-tests-" + Guid.NewGuid().ToString("N"));

    private readonly IConfiguration _configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:Password"] = Secret })
        .Build();

    private static readonly SeedTypeRegistration[] Registrations =
        [new SeedTypeRegistration<Node>(), new SeedTypeRegistration<Tag>(), new SeedTypeRegistration<Blob>(), new SeedTypeRegistration<Account>()];

    public SeedPlanTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task KeysRunInTheOrderOfTheirReferencesWithTheIdsOfEarlierKeys()
    {
        // A -> B -> C in the manifest, so C runs first
        Write("""{ "KeyPrefix": "$ref:", "Nodes": ["A", "B", "C"], "Tags": ["T"] }""",
            ("nodes.seed.json", """
                {
                  "$ref:A": { "Name": "a", "Parent": "$ref:B" },
                  "$ref:B": { "Name": "b", "Parent": "$ref:C" },
                  "$ref:C": { "Name": "c" }
                }
                """),
            ("tags.seed.json", """{ "$ref:T": { "Text": "t", "Node": "$ref:A" } }"""));

        var plan = SeedPlan.Load(_folder, Registrations, _configuration);
        Assert.Equal([["C"], ["B"], ["A"], ["T"]], plan.Levels.Select(l => l.Select(d => d.Key).ToArray()).ToArray());

        var journal = new Journal();
        var services = new ServiceCollection()
            .AddSingleton(journal)
            .AddSeedType<Node, NodeHandler>()
            .AddSeedType<Tag, TagHandler>()
            .BuildServiceProvider();
        var waits = 0;

        var ids = await new SeedRunner(_configuration, NullLogger.Instance).RunAsync(plan, services, _ => { waits++; return Task.CompletedTask; },
            TestContext.Current.CancellationToken);

        Assert.Equal(["c", "b", "a", "t"], journal.Names);
        Assert.Equal(ids["C"], journal.ParentIds["b"]);
        Assert.Equal(ids["B"], journal.ParentIds["a"]);
        Assert.Equal(ids["A"], journal.ParentIds["t"]);
        // the tag handler read the value of the node it references
        Assert.Equal("a", journal.ReferencedNames["t"]);
        Assert.Equal(4, waits);
    }

    [Fact]
    public void EnvValuesComeFromTheConfigurationAndOptionalOnesMayBeMissing()
    {
        Write("""{ "KeyPrefix": "#", "Accounts": ["Bob", "Room"] }""",
            ("accounts.seed.json", """
                {
                  "#Bob": { "Login": "bob", "Password": "$env:Seed__Password" },
                  "#Room": { "Login": "room", "Password": "$env:Seed__Missing?" }
                }
                """));

        var plan = SeedPlan.Load(_folder, Registrations, _configuration);
        var reader = plan.Reader(_configuration, _ => Guid.Empty);
        var values = plan.Levels.Single().ToDictionary(d => d.Key, d => (Account)reader.Read(d.Value, d.Type.Type));

        Assert.Equal(Secret, values["Bob"].Password);
        Assert.Equal("", values["Room"].Password);
    }

    [Fact]
    public void FilesAreRelativeToTheSeedFolderOrToTheHost()
    {
        File.WriteAllText(Path.Combine(_folder, "data.bin"), "x");
        var hostFile = Path.GetFileName(typeof(SeedPlan).Assembly.Location);
        Write("""{ "KeyPrefix": "$ref:", "Blobs": ["Local", "Host"] }""",
            ("blobs.seed.json", $$"""
                {
                  "$ref:Local": { "File": "data.bin" },
                  "$ref:Host": { "File": "$app:{{hostFile}}" }
                }
                """));

        var plan = SeedPlan.Load(_folder, Registrations, _configuration);
        var reader = plan.Reader(_configuration, _ => Guid.Empty);
        var files = plan.Levels.Single().ToDictionary(d => d.Key, d => ((Blob)reader.Read(d.Value, d.Type.Type)).File.Path);

        Assert.Equal(Path.Combine(_folder, "data.bin"), files["Local"]);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, hostFile), files["Host"]);
    }

    // each broken folder stops with an error that names the file and the key, never the value of a secret
    [Theory]
    [InlineData("missing", "seed-manifest.json: $ref:B (Nodes) is not defined")]
    [InlineData("unknown-key", "nodes.seed.json: $ref:X is not a key of seed-manifest.json")]
    [InlineData("unknown-section", "seed-manifest.json: unknown section Things")]
    [InlineData("twice", "nodes.seed.json: $ref:B is already defined in more.seed.json")]
    [InlineData("bad-reference", "nodes.seed.json: $ref:B: $ref:Y is not a key of seed-manifest.json")]
    [InlineData("wrong-type", "tags.seed.json: $ref:T: $ref:Bob is a key of Accounts, this field takes a key of Nodes")]
    [InlineData("cycle", "references form a cycle: $ref:A -> $ref:B -> $ref:A")]
    [InlineData("env", "accounts.seed.json: $ref:Bob: $env:Seed__Nope is not set")]
    [InlineData("file", "blobs.seed.json: $ref:Dll: the file $app:Plugins/None/None.dll does not exist")]
    [InlineData("property", "nodes.seed.json: $ref:B: The JSON property 'Colour' could not be mapped")]
    [InlineData("reference-in-text", "nodes.seed.json: $ref:B: a reference ($ref:...) fits only a field of a reference type")]
    public void ABrokenFolderListsItsErrorWithFileAndKey(string broken, string expected)
    {
        var nodes = new Dictionary<string, string>
        {
            ["A"] = """{ "Name": "a" }""",
            ["B"] = """{ "Name": "b", "Parent": "$ref:A" }"""
        };
        var sections = """ "Nodes": ["A", "B"], "Accounts": ["Bob"] """;
        var extra = new List<(string, string)>
        {
            ("accounts.seed.json", """{ "$ref:Bob": { "Login": "bob", "Password": "$env:Seed__Password" } }""")
        };

        switch (broken)
        {
            case "missing": nodes.Remove("B"); break;
            case "unknown-key": nodes["X"] = """{ "Name": "x" }"""; break;
            case "unknown-section": sections += """, "Things": ["Z"] """; break;
            case "twice": extra.Add(("more.seed.json", """{ "$ref:B": { "Name": "again" } }""")); break;
            case "bad-reference": nodes["B"] = """{ "Name": "b", "Parent": "$ref:Y" }"""; break;
            case "wrong-type":
                sections += """, "Tags": ["T"] """;
                extra.Add(("tags.seed.json", """{ "$ref:T": { "Text": "t", "Node": "$ref:Bob" } }"""));
                break;
            case "cycle": nodes["A"] = """{ "Name": "a", "Parent": "$ref:B" }"""; break;
            case "env": extra[0] = ("accounts.seed.json", """{ "$ref:Bob": { "Login": "bob", "Password": "$env:Seed__Nope" } }"""); break;
            case "file":
                sections += """, "Blobs": ["Dll"] """;
                extra.Add(("blobs.seed.json", """{ "$ref:Dll": { "File": "$app:Plugins/None/None.dll" } }"""));
                break;
            case "property": nodes["B"] = """{ "Name": "b", "Colour": "red" }"""; break;
            case "reference-in-text": nodes["B"] = """{ "Name": "$ref:A" }"""; break;
        }

        var nodesFile = "{" + string.Join(",", nodes.Select(n => $"\"$ref:{n.Key}\": {n.Value}")) + "}";
        Write("{ \"KeyPrefix\": \"$ref:\", " + sections + " }", extra.Prepend(("nodes.seed.json", nodesFile)).ToArray());

        var exception = Assert.Throws<SeedValidationException>(() => SeedPlan.Load(_folder, Registrations, _configuration));

        Assert.Contains(exception.Errors, e => e.Contains(expected, StringComparison.Ordinal));
        Assert.DoesNotContain(Secret, exception.Message);
    }

    [Fact]
    public void AFolderWithoutAManifestIsAnError()
    {
        var exception = Assert.Throws<SeedValidationException>(() => SeedPlan.Load(_folder, Registrations, _configuration));
        Assert.Contains("seed-manifest.json: the file does not exist", exception.Message);
    }

    private void Write(string manifest, params (string File, string Content)[] files)
    {
        File.WriteAllText(Path.Combine(_folder, SeedPlan.ManifestFile), manifest);
        foreach (var (file, content) in files)
            File.WriteAllText(Path.Combine(_folder, file), content);
    }

    [ManifestType("Nodes")]
    public sealed record Node(string Name, Ref<Node>? Parent = null) : IManifestType;

    [ManifestType("Tags")]
    public sealed record Tag(string Text, Ref<Node> Node) : IManifestType;

    [ManifestType("Blobs")]
    public sealed record Blob(SeedFile File) : IManifestType;

    [ManifestType("Accounts")]
    public sealed record Account(string Login, string Password) : IManifestType;

    public sealed class Journal
    {
        public List<string> Names { get; } = new();
        public Dictionary<string, Guid> ParentIds { get; } = new();
        public Dictionary<string, string> ReferencedNames { get; } = new();
    }

    public sealed class NodeHandler(Journal journal) : IManifestDeclarationHandler<Node>
    {
        public Task<Guid> HandleAsync(Node value, SeedContext context, CancellationToken cancellationToken)
        {
            journal.Names.Add(value.Name);
            if (value.Parent is { } parent)
                journal.ParentIds[value.Name] = parent.Id;
            return Task.FromResult(Guid.NewGuid());
        }
    }

    public sealed class TagHandler(Journal journal) : IManifestDeclarationHandler<Tag>
    {
        public Task<Guid> HandleAsync(Tag value, SeedContext context, CancellationToken cancellationToken)
        {
            journal.Names.Add(value.Text);
            journal.ParentIds[value.Text] = value.Node.Id;
            journal.ReferencedNames[value.Text] = context.ValueOf(value.Node).Name;
            return Task.FromResult(Guid.NewGuid());
        }
    }
}
