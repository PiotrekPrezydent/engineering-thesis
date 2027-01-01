using Microsoft.AspNetCore.Components;

namespace Dara.Clients.Web.UnitTests.Support;

// the address bar of the browser on the page of the groups
public sealed class StubNavigation : NavigationManager
{
    public StubNavigation(string origin) => Initialize(origin, origin + "my/groups");

    public List<string> Opened { get; } = [];

    protected override void NavigateToCore(string uri, NavigationOptions options) => Opened.Add(uri);
}
