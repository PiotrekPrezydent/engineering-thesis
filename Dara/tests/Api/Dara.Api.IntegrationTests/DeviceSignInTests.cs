using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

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
}
