using System.Text.Json;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners.Events;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.UnitTests.AgentOwners;

// the keys and the configurations of one account
public class AgentOwnerTests
{
    private static readonly EncryptedApiKey Secret = new("encrypted");

    private readonly AgentOwner _owner = AgentOwner.Create(new UserId(Guid.NewGuid()));

    public static TheoryData<string?> WrongNames => [(string?)null, "", "   ", new string('a', 101)];

    public static TheoryData<string?> WrongProviders => [(string?)null, "", "   ", new string('a', 51)];

    private AgentConfiguration AddConfiguration(string name = "home", string provider = "google", string model = "gemini", ApiKeyId? apiKeyId = null,
        string? systemPrompt = null, Uri? endpoint = null) => _owner.AddConfiguration(name, provider, model, apiKeyId, endpoint, systemPrompt);

    [Theory]
    [MemberData(nameof(WrongNames))]
    public void KeyAndConfigurationNeedANameOfAtMostOneHundredCharacters(string? name)
    {
        AssertBroken<AgentSettingNameMustBeValidRule>(() => _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), name!, "google", Secret));
        AssertBroken<AgentSettingNameMustBeValidRule>(() => AddConfiguration(name: name!));

        Assert.Empty(_owner.ApiKeys);
        Assert.Empty(_owner.Configurations);
    }

    [Theory]
    [MemberData(nameof(WrongProviders))]
    public void KeyAndConfigurationNeedAProviderOfAtMostFiftyCharacters(string? provider)
    {
        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "key", "google", Secret);

        AssertBroken<ModelProviderMustBeValidRule>(() => _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "another", provider!, Secret));
        AssertBroken<ModelProviderMustBeValidRule>(() => AddConfiguration(provider: provider!));
        AssertBroken<ModelProviderMustBeValidRule>(() => AddConfiguration(provider: provider!, apiKeyId: key.Id));

        Assert.Single(_owner.ApiKeys);
        Assert.Empty(_owner.Configurations);
    }

    [Fact]
    public void ModelNameMustBeGivenAndHaveAtMostTwoHundredCharacters()
    {
        AssertBroken<ModelNameMustBeValidRule>(() => AddConfiguration(model: null!));
        AssertBroken<ModelNameMustBeValidRule>(() => AddConfiguration(model: "  "));
        AssertBroken<ModelNameMustBeValidRule>(() => AddConfiguration(model: new string('m', 201)));

        Assert.Empty(_owner.Configurations);
    }

    [Fact]
    public void SystemPromptHasAtMostFourThousandCharacters()
    {
        AssertBroken<SystemPromptMustNotBeTooLongRule>(() => AddConfiguration(systemPrompt: new string('p', 4001)));

        Assert.Empty(_owner.Configurations);
    }

    [Fact]
    public void ConfigurationWithoutASystemPromptHasAnEmptyOne()
    {
        Assert.Equal("", AddConfiguration(systemPrompt: null).SystemPrompt);
    }

    // spaces around a value are not a part of it, so they do not count
    [Fact]
    public void LongestValuesAreKeptWithoutTheSpacesAroundThem()
    {
        var (name, provider, model, prompt) = (new string('n', 100), new string('v', 50), new string('m', 200), new string('p', 4000));

        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), $" {name} ", $" {provider} ", Secret);
        var configuration = AddConfiguration($" {name} ", $" {provider} ", $" {model} ", key.Id, $" {prompt} ");

        Assert.Equal((name, provider), (key.Name, key.ProviderName));
        Assert.Equal((name, provider, model, prompt),
            (configuration.Name, configuration.ProviderName, configuration.ModelName, configuration.SystemPrompt));
    }

    [Fact]
    public void KeyChangesOnlyInWhatIsGiven()
    {
        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "old name", "google", Secret);
        var newSecret = new EncryptedApiKey("another");

        _owner.ChangeApiKey(key.Id, null, newSecret);
        Assert.Equal(("old name", newSecret), (key.Name, key.EncryptedKey));

        _owner.ChangeApiKey(key.Id, " new name ", null);
        Assert.Equal(("new name", newSecret), (key.Name, key.EncryptedKey));
    }

    [Theory]
    [MemberData(nameof(WrongNames))]
    public void RefusedChangeLeavesTheOldSettings(string? name)
    {
        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "key", "google", Secret);
        var configuration = AddConfiguration(apiKeyId: key.Id, systemPrompt: "be short");

        AssertBroken<AgentSettingNameMustBeValidRule>(() =>
            _owner.ChangeConfiguration(configuration.Id, name!, "ollama", "llama", null, null, "be long"));
        if (name is not null)
            AssertBroken<AgentSettingNameMustBeValidRule>(() => _owner.ChangeApiKey(key.Id, name, new EncryptedApiKey("another")));

        Assert.Equal(("key", Secret), (key.Name, key.EncryptedKey));
        Assert.Equal(("home", "google", "gemini", key.Id, "be short"),
            (configuration.Name, configuration.ProviderName, configuration.ModelName, configuration.ApiKeyId, configuration.SystemPrompt));
    }

    [Fact]
    public void KeyFitsOnlyItsProviderInAnyLetterCase()
    {
        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "key", "google", Secret);

        AssertBroken<ApiKeyProviderMustMatchRule>(() => AddConfiguration(provider: "ollama", apiKeyId: key.Id));
        var configuration = AddConfiguration(provider: " Google ", apiKeyId: key.Id);
        AssertBroken<ApiKeyProviderMustMatchRule>(() =>
            _owner.ChangeConfiguration(configuration.Id, "home", "ollama", "llama", key.Id, null, null));

        Assert.Equal(("Google", key.Id), (configuration.ProviderName, configuration.ApiKeyId));
    }

    [Fact]
    public void UsedKeyStaysUntilNoConfigurationNeedsIt()
    {
        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "key", "google", Secret);
        var configuration = AddConfiguration(apiKeyId: key.Id);

        AssertBroken<ApiKeyInUseCannotBeRemovedRule>(() => _owner.RemoveApiKey(key.Id));
        Assert.Same(key, _owner.FindApiKey(key.Id));

        _owner.ChangeConfiguration(configuration.Id, "home", "google", "gemini", null, null, null);
        _owner.RemoveApiKey(key.Id);

        Assert.Empty(_owner.ApiKeys);
    }

    [Fact]
    public void RemovedConfigurationIsGoneAndItsGroupsLearnAboutIt()
    {
        var configuration = AddConfiguration();
        var other = AddConfiguration("work");

        _owner.RemoveConfiguration(configuration.Id);

        Assert.Equal([other], _owner.Configurations);
        Assert.Null(_owner.TakeSnapshot(configuration.Id));
        var removed = Assert.IsType<AgentConfigurationRemovedDomainEvent>(Assert.Single(_owner.DomainEvents));
        Assert.Equal((_owner.Id, configuration.Id), (removed.UserId, removed.AgentConfigurationId));
    }

    [Theory]
    [InlineData("http://localhost:11434/v1")]
    [InlineData("https://models.example.com:8443/api/")]
    public void EndpointIsAnAbsoluteHttpAddress(string endpoint)
    {
        Assert.Equal(new Uri(endpoint), AddConfiguration(endpoint: new Uri(endpoint)).Endpoint);
    }

    [Theory]
    [InlineData("/v1")]
    [InlineData("ftp://models.example.com")]
    [InlineData("file:///c:/models")]
    // everybody who sees the configuration sees the address, and a secret in it would also reach the logs
    [InlineData("https://bob:secret@models.example.com/v1")]
    [InlineData("https://models.example.com/v1?key=secret")]
    [InlineData("https://models.example.com/v1#key")]
    public void EndpointMustBeAnAbsoluteHttpOrHttpsAddress(string endpoint)
    {
        AssertBroken<EndpointMustBeAbsoluteHttpUriRule>(() => AddConfiguration(endpoint: new Uri(endpoint, UriKind.RelativeOrAbsolute)));
        Assert.Empty(_owner.Configurations);
    }

    [Fact]
    public void EndpointHasAtMostFiveHundredCharacters()
    {
        const string server = "https://models.example.com/";

        AddConfiguration(endpoint: new Uri(server + new string('a', 500 - server.Length)));

        AssertBroken<EndpointMustBeAbsoluteHttpUriRule>(() => AddConfiguration(endpoint: new Uri(server + new string('a', 501 - server.Length))));
    }

    [Fact]
    public void EndpointCanBeClearedForACloudProvider()
    {
        var configuration = AddConfiguration(provider: "openai", endpoint: new Uri("http://localhost:11434"));

        _owner.ChangeConfiguration(configuration.Id, "cloud", "google", "gemini-2.5-flash", null, null, null);

        Assert.Null(configuration.Endpoint);
    }

    [Fact]
    public void ApiKeyStaysOutOfTheSnapshot()
    {
        var key = _owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "my key", "google", Secret);

        var snapshot = _owner.TakeSnapshot(AddConfiguration(apiKeyId: key.Id).Id)!;

        Assert.Equal(key.Id, snapshot.ApiKeyId);
        Assert.DoesNotContain(Secret.CipherText, JsonSerializer.Serialize(snapshot));
    }

    [Fact]
    public void SettingsTheAccountDoesNotHaveAreRefused()
    {
        var stranger = AgentOwner.Create(new UserId(Guid.NewGuid()));
        var key = stranger.AddApiKey(new ApiKeyId(Guid.NewGuid()), "key", "google", Secret);
        var configuration = stranger.AddConfiguration("home", "google", "gemini", key.Id, null, null);

        AssertBroken<ApiKeyMustExistRule>(() => AddConfiguration(apiKeyId: key.Id));
        AssertBroken<ApiKeyMustExistRule>(() => _owner.ChangeApiKey(key.Id, "mine", null));
        AssertBroken<ApiKeyMustExistRule>(() => _owner.RemoveApiKey(key.Id));
        AssertBroken<AgentConfigurationMustExistRule>(() =>
            _owner.ChangeConfiguration(configuration.Id, "mine", "google", "gemini", null, null, null));
        AssertBroken<AgentConfigurationMustExistRule>(() => _owner.RemoveConfiguration(configuration.Id));
    }
}
