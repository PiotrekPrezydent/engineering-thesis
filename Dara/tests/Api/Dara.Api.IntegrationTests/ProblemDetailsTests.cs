using System.Net.Http.Headers;
using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Api.IntegrationTests;

// a client decides by the code of a refusal, so the code, the status and the shape of the answer do not change
public class ProblemDetailsTests(World world)
{
    [Fact]
    public async Task BrokenRuleHasItsOwnCode()
    {
        var wrongPassword = await world.Carol.Panel.PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest("wrong password", "another good password"));
        ShouldBeProblem(wrongPassword, 403, "invalid_password");

        // a member of the group joins again, its owner leaves the others
        var group = await world.AnnasPhone.Caller.GetAsync<GroupResponse>(GroupRoutes.Group(world.Ids.Group));
        ShouldBeProblem(await world.BensPhone.Caller.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(group.JoinCode!.JoinCode)), 409, "already_member");
        ShouldBeProblem(await world.AnnasPhone.Caller.PostAsync(GroupRoutes.Leave(group.GroupId)), 409, "owner_cannot_leave");

        ShouldBeProblem(await world.Anna.Panel.DeleteAsync(StorageServerRoutes.StorageServer(world.Ids.Server)), 409, "storage_server_in_use");
        ShouldBeProblem(await RegisterServerAsync("ftp", "http://files.example.test"), 400, "unknown_storage_type");
        ShouldBeProblem(await RegisterServerAsync(MemoryFileStorage.TypeName, "http://10.0.0.1"), 400, "address_not_allowed");
    }

    [Fact]
    public async Task TextOutsideTheContractHasItsOwnCode()
    {
        var phone = world.AnnasPhone.Caller;
        var messages = GroupRoutes.Messages(world.Ids.Group);
        ShouldBeProblem(await phone.PostAsync(messages, new SendGroupMessageRequest("chat", "hello")), 400, "invalid_channel");
        ShouldBeProblem(await phone.GetAsync(messages + "?channel=1"), 400, "invalid_channel");

        var settings = InstallationRoutes.Settings(world.Ids.Installation);
        ShouldBeProblem(await phone.PutAsync(settings, new ChangeInstallationSettingsRequest([new("DisableMethod", "Tools.Run", null, null)])),
            400, "invalid_setting_kind");
        ShouldBeProblem(await phone.PutAsync(settings, new ChangeInstallationSettingsRequest([new("fixed_parameter_value", "Tools.Run", "a", null)])),
            400, "rule_broken");
    }

    [Fact]
    public async Task OtherBrokenRuleHasItsName()
    {
        var answer = await world.Carol.Panel.PostAsync(GroupRoutes.Groups, new CreateGroupRequest(""));

        ShouldBeProblem(answer, 400, "rule_broken");
        Assert.Equal("GroupNameMustBeValidRule", answer.Field("rule"));
    }

    [Fact]
    public async Task MissingResourceIsNotFound()
    {
        ShouldBeProblem(await world.Carol.Panel.GetAsync(GroupRoutes.Group(Guid.NewGuid())), 404, "not_found");
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "name": null }""")]
    [InlineData("""{ "name": 7 }""")]
    public async Task BodyAgainstTheContractIsRefused(string body)
    {
        ShouldBeProblem(await world.Carol.Panel.PostAsync(GroupRoutes.Groups, body), 400, "invalid_request");
    }

    [Theory]
    [InlineData("/agent-runs?limit=many")]
    [InlineData("/plugins?serverId=files")]
    public async Task QueryOfAWrongTypeIsRefused(string path)
    {
        ShouldBeProblem(await world.Carol.Panel.GetAsync(path), 400, "invalid_request");
    }

    [Fact]
    public async Task FormWithoutAFileIsRefused()
    {
        var form = new FormContent(new Dictionary<string, string> { ["name"] = "Empty" });

        ShouldBeProblem(await world.CarolsPhone.Caller.SendFormAsync(PluginRoutes.Prefix, form), 400, "invalid_request");
    }

    [Fact]
    public async Task FormThatCannotBeReadIsRefused()
    {
        var phone = world.CarolsPhone.Caller;
        var manyFields = new FormContent(Enumerable.Range(0, 2000).ToDictionary(i => $"field{i}", _ => "x"), "file", [1]);
        var brokenOff = new StringContent("--x\r\nContent-Disposition: form-data; name=\"name\"\r\n\r\nLamp");
        brokenOff.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=x");

        ShouldBeProblem(await phone.SendFormAsync(PluginRoutes.Prefix, manyFields), 400, "invalid_request");
        ShouldBeProblem(await phone.PostAsync(PluginRoutes.Prefix, brokenOff), 400, "invalid_request");
    }

    // the first file is over the limit of a file, the second one also over the limit of the whole request
    [Theory]
    [InlineData(1001)]
    [InlineData(2 * 1024 * 1024)]
    public async Task TooLargeFileIsRefusedWithItsLimit(int size)
    {
        await using var host = await TestHost.StartAsync(TestContext.Current.CancellationToken,
            changes: new Dictionary<string, string> { ["Plugins:MaxUploadBytes"] = "1000" });
        var phone = await host.RegisterDeviceAsync(await host.RegisterAccountAsync("anna"), "Phone");
        var form = new FormContent(new Dictionary<string, string> { ["name"] = "Large" }, "file", new byte[size]);

        var answer = await (phone.Caller with { ExpectContinue = true }).SendFormAsync(PluginRoutes.Prefix, form);

        ShouldBeProblem(answer, 413, "file_too_large");
        Assert.Contains("1000 bytes", answer.Field("detail"));
    }

    [Fact]
    public async Task EmptyPlaceInAListIsRefused()
    {
        var answer = await world.AnnasPhone.Caller.PutAsync(InstallationRoutes.Settings(world.Ids.Installation), """{ "settings": [null] }""");

        ShouldBeProblem(answer, 400, "invalid_request");
    }

    [Fact]
    public async Task FileThatIsNotAPluginIsRefused()
    {
        var form = new FormContent(new Dictionary<string, string> { ["name"] = "Text", ["serverId"] = world.Ids.Server.ToString() }, "file", [1, 2, 3]);

        var answer = await world.Anna.Panel.SendFormAsync(PluginRoutes.Prefix, form);

        ShouldBeProblem(answer, 400, "plugin_rejected");
        Assert.NotEmpty(answer.Json()!["problems"]!.AsArray());
    }

    [Fact]
    public async Task TooLongSignInIsRefusedBeforeItIsRead()
    {
        var answer = await world.Host.Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest("anna", new string('x', 17 * 1024)));

        ShouldBeProblem(answer, 413, "invalid_request");
    }

    // these come from the framework, a client tells them apart by the missing code
    [Fact]
    public async Task UnknownRouteAndWrongMediaTypeHaveNoCode()
    {
        var unknown = await world.Carol.Panel.GetAsync("/no-such-route");
        var text = await world.Carol.Panel.PostAsync(GroupRoutes.Groups, new StringContent("name"));

        unknown.ShouldBe(404);
        text.ShouldBe(415);
        Assert.All([unknown, text], a =>
        {
            Assert.Equal("application/problem+json", a.MediaType);
            Assert.Null(a.Code);
        });
    }

    private Task<Answer> RegisterServerAsync(string type, string url) =>
        world.Carol.Panel.PostAsync(StorageServerRoutes.StorageServers, new RegisterStorageServerRequest("Refused", type, url, null));

    private static void ShouldBeProblem(Answer answer, int status, string code)
    {
        answer.ShouldBe(status, code);
        Assert.Equal("application/problem+json", answer.MediaType);
        Assert.Equal($"/problems/{code}", answer.Field("type"));
        Assert.Equal(status.ToString(), answer.Field("status"));
        Assert.False(string.IsNullOrEmpty(answer.Field("traceId")));
    }
}
