using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Testing;

namespace Dara.Api.IntegrationTests;

// another code typed on a device that already works
public class DeviceSignInTests(World world)
{
    [Fact]
    public async Task RefusedCodeLeavesTheDeviceConnected()
    {
        var account = await world.Host.RegisterAccountAsync("refused-code");
        await using var device = await SdkDevice.RegisterAsync(world.Host, account, "Desk");
        var id = device.Id;

        Assert.False((await device.RegisterAgainAsync("WRONG-CODE")).Succeeded);
        Assert.False((await device.LoginAsync("WRONG-CODE")).Succeeded);

        Assert.True(device.IsConnected);
        Assert.Equal(0, device.TimesDisconnected);
        Assert.Equal(id, device.Id);
    }

    [Fact]
    public async Task AcceptedCodeConnectsTheDeviceAsTheNewClient()
    {
        var account = await world.Host.RegisterAccountAsync("accepted-code");
        await using var device = await SdkDevice.RegisterAsync(world.Host, account, "Desk");
        var id = device.Id;
        var code = (await account.Panel.PostAsync(ClientRoutes.RegistrationCodes)).Read<ClientCodeResponse>().Code;

        var result = await device.RegisterAgainAsync(code);

        Assert.True(result.Succeeded, result.Error);
        Assert.NotEqual(id, device.Id);
        // the connection of the new client, not the one that was open before
        Assert.True(device.IsConnected);
        Assert.Equal(2, device.TimesConnected);
    }

    // the server closes the connection from before while the device waits for the answer
    [Fact]
    public async Task OwnLoginCodeKeepsTheDeviceSignedIn()
    {
        var account = await world.Host.RegisterAccountAsync("own-code");
        await using var device = await SdkDevice.RegisterAsync(world.Host, account, "Desk");
        var code = (await account.Panel.PostAsync(ClientRoutes.LoginCodes(device.Id))).Read<ClientCodeResponse>().Code;

        Assert.True((await device.LoginAsync(code)).Succeeded);

        Assert.True(device.IsConnected);
        Assert.Equal(0, device.TimesSessionEnded);
    }

    [Fact]
    public async Task NewCopyOfTheDeviceSignsTheEarlierOneOut()
    {
        var account = await world.Host.RegisterAccountAsync("moved-device");
        await using var device = await SdkDevice.RegisterAsync(world.Host, account, "Desk");

        await using var copy = await device.SignInOnAnotherComputerAsync(account);

        await Eventually.WaitUntilAsync(() => device.TimesSessionEnded == 1, "the end of the session of the earlier copy");
        Assert.False(device.IsSignedIn);
        Assert.False(device.IsConnected);
        Assert.True(copy.IsConnected);
    }
}
