using Dara.Clients.Web;
using Dara.Clients.Web.Api.Authorization;
using Dara.Clients.Web.Api.Groups;
using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Clients.Web.Api.Plugins;
using Dara.Clients.Web.Components.Feedback;
using Dara.Clients.Web.Live;
using Dara.Clients.Web.Session;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// same origin as the api host: the panel and the api share <origin>/, the browser sends the cookie itself
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<PanelHttp>();
builder.Services.AddScoped<AntiforgeryTokenStore>();

// one class per area of routes
builder.Services.AddScoped<AuthApi>();
builder.Services.AddScoped<AccountApi>();
builder.Services.AddScoped<ClientsApi>();
builder.Services.AddScoped<UsersApi>();
builder.Services.AddScoped<AccessApi>();
builder.Services.AddScoped<GroupsApi>();
builder.Services.AddScoped<MessagesApi>();
builder.Services.AddScoped<GroupAgentApi>();
builder.Services.AddScoped<AgentRunsApi>();
builder.Services.AddScoped<ToolCallsApi>();
builder.Services.AddScoped<AgentOwnersApi>();
builder.Services.AddScoped<StorageServersApi>();
builder.Services.AddScoped<PluginsApi>();
builder.Services.AddScoped<InstallationsApi>();

builder.Services.AddScoped<AccountSession>();
builder.Services.AddScoped<ActingClientState>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<CrumbNames>();

// the hub /app: MainLayout starts it after the sign-in, AccountSession stops it on the sign-out
builder.Services.AddScoped<PanelHubEvents>();
builder.Services.AddScoped<PanelHub>();

await builder.Build().RunAsync();
