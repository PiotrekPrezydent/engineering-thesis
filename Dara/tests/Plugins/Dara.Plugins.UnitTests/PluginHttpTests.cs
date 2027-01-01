using System.Reflection;
using System.Text;
using Dara.Testing;

namespace Dara.Plugins.UnitTests;

// the address comes from the model, so the hosts of the installation are what keeps the plugin away from the rest of the
// network; every plugin has its own copy of the class, so each copy is checked
public class PluginHttpTests
{
    private const string Host = "127.0.0.1";

    public static TheoryData<string> Plugins => ["Feeds", "NetworkProbe", "Weather", "WebReader", "Wikipedia"];

    [Theory]
    [MemberData(nameof(Plugins))]
    public async Task HostThatIsNotAllowedGetsNoRequest(string plugin)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", "secret"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => GetAsync(plugin, $"http://{Host}:{server.Port}/", "example.com"));

        Assert.Empty(server.Requests);
    }

    // localhost is another name than 127.0.0.1, so it is a host outside the list
    [Theory]
    [MemberData(nameof(Plugins))]
    public async Task RedirectToAHostThatIsNotAllowedIsNotFollowed(string plugin)
    {
        await using var inside = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", "secret"));
        await using var allowed = new LoopbackServer(_ => Redirect($"http://localhost:{inside.Port}/"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => GetAsync(plugin, $"http://{Host}:{allowed.Port}/", Host));

        Assert.Single(allowed.Requests);
        Assert.Empty(inside.Requests);
    }

    [Theory]
    [MemberData(nameof(Plugins))]
    public async Task RedirectsEnd(string plugin)
    {
        await using var server = new LoopbackServer(_ => Redirect("/again"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => GetAsync(plugin, $"http://{Host}:{server.Port}/", Host));

        Assert.Equal(4, server.Requests.Count);
    }

    [Theory]
    [MemberData(nameof(Plugins))]
    public async Task LongAnswerIsCutAtTheLimit(string plugin)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("200 OK", new string('a', 5000)));

        var (text, cut) = await GetAsync(plugin, $"http://{Host}:{server.Port}/", Host);

        Assert.Equal((1024, true), (text.Length, cut));
    }

    [Theory]
    [MemberData(nameof(Plugins))]
    public async Task OldPolishPageKeepsItsLetters(string plugin)
    {
        // "żółw" in windows-1250
        byte[] body = [0xBF, 0xF3, 0xB3, 0x77];
        var head = $"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: close\r\nContent-Type: text/html; charset=windows-1250\r\n\r\n";
        await using var server = new LoopbackServer(_ => [.. Encoding.ASCII.GetBytes(head), .. body]);

        Assert.Equal(("żółw", false), await GetAsync(plugin, $"http://{Host}:{server.Port}/", Host));
    }

    // an address puts IPv6 in brackets, the owner of the device may leave them out
    [Theory]
    [MemberData(nameof(Plugins))]
    public void IPv6HostIsAllowedWithAndWithoutBrackets(string plugin)
    {
        var address = new Uri("http://[fd00::20]:8080/");

        CheckHost(plugin, "fd00::20", address);
        CheckHost(plugin, "[FD00::20]", address);
        Assert.ThrowsAny<Exception>(() => CheckHost(plugin, "fd00::21", address));
    }

    private static void CheckHost(string plugin, string allowedHosts, Uri address)
    {
        var hosts = NewAllowList(plugin, allowedHosts);
        hosts.GetType().GetMethod("Check")!.Invoke(hosts, [address]);
    }

    private static object NewAllowList(string plugin, string allowedHosts)
    {
        var type = Assembly.Load($"Dara.Plugins.{plugin}").GetType($"Dara.Plugins.{plugin}.Guards.HostAllowList", true)!;
        return Activator.CreateInstance(type, allowedHosts)!;
    }

    private static byte[] Redirect(string address) => LoopbackServer.Answer("302 Found", headers: $"Location: {address}\r\n");

    private static async Task<(string Text, bool Cut)> GetAsync(string plugin, string address, string allowedHosts)
    {
        var assembly = Assembly.Load($"Dara.Plugins.{plugin}");
        var hosts = NewAllowList(plugin, allowedHosts);
        var method = assembly.GetType($"Dara.Plugins.{plugin}.Http.PluginHttp", true)!.GetMethod("GetLimitedStringAsync")!;

        var answer = (Task)method.Invoke(null, [new Uri(address), hosts, 1, TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken])!;
        await answer;
        var result = answer.GetType().GetProperty("Result")!.GetValue(answer)!;
        return ((string)Read("Text"), (bool)Read("Cut"));

        object Read(string property) => result.GetType().GetProperty(property)!.GetValue(result)!;
    }
}
