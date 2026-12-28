using Dara.DevTools.Clients;
using Dara.Testing;

namespace Dara.DevTools.UnitTests;

// a wrong password is one thing, a host that refuses to check it another: only the first one asks for other seed data
public class PanelSignInTests
{
    [Theory]
    [InlineData("204 No Content", true)]
    [InlineData("401 Unauthorized", false)]
    public async Task PasswordIsTakenOrRefused(string status, bool expected)
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer(status));
        using var panel = new PanelApi(new Uri($"http://127.0.0.1:{server.Port}"));

        Assert.Equal(expected, await panel.SignInAsync("anna", "password"));
    }

    [Fact]
    public async Task TooManyAttemptsAreNotAWrongPassword()
    {
        await using var server = new LoopbackServer(_ => LoopbackServer.Answer("429 Too Many Requests", "too many attempts, try again later"));
        using var panel = new PanelApi(new Uri($"http://127.0.0.1:{server.Port}"));

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => panel.SignInAsync("anna", "password"));

        Assert.Contains("429", refusal.Message);
        Assert.Contains("too many attempts", refusal.Message);
    }
}
