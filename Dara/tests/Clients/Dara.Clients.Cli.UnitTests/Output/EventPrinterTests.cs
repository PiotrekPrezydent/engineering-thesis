using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk.Events.Hub;
using Dara.Contracts.Hub;
using Dara.Contracts.Notifications;

namespace Dara.Clients.Cli.UnitTests.Output;

public class EventPrinterTests
{
    // the signal comes to every client of the account, and mp shows only the plugins of this one
    [Fact]
    public void ChangeOfPluginsIsPrintedOnlyByItsOwnClient()
    {
        var own = Guid.NewGuid();
        var written = new StringWriter();
        var printer = new EventPrinter(new ConsoleOutput(written, written), () => own);

        printer.Print(PluginsOf(Guid.NewGuid()));
        Assert.Empty(written.ToString());

        printer.Print(PluginsOf(own));
        Assert.Contains("the plugins of this client changed: mp", written.ToString());
    }

    private static HubNotificationReceived PluginsOf(Guid clientId) =>
        new(nameof(IAppHubClient.OnClientPluginsChanged), new ClientPluginsChangedNotification(clientId));
}
