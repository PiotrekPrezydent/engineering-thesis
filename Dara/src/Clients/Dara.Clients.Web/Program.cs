using Dara.Clients.Web;
using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Components.Feedback;
using Dara.Clients.Web.Session;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// same origin as the api host: the panel and the api share <origin>/, the browser sends the cookie itself
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<AccountSession>();
builder.Services.AddScoped<ActingClientState>();
builder.Services.AddScoped<PanelHttp>();
builder.Services.AddScoped<AntiforgeryTokenStore>();
builder.Services.AddScoped<ToastService>();

await builder.Build().RunAsync();
