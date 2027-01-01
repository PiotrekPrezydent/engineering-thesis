using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;

namespace Dara.Clients.Web.UnitTests.Support;

// one component as the browser shows it now; nothing can be clicked and no script runs after a render
public sealed class Screen(HtmlRenderer renderer, HtmlRootComponent component)
{
    public Task<string> HtmlAsync() => renderer.Dispatcher.InvokeAsync(component.ToHtmlString);
}
