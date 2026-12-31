using Dara.Storage.Api.Authentication;
using Dara.Storage.Api.Configuration;
using Dara.Storage.Api.Endpoints;
using Dara.Storage.Api.Files;
using Dara.Storage.Api.Problems;

namespace Dara.Storage.Api;

// a small s3-like file server: objects are files of <root>/<bucket>/<key>, no signatures, one api key header. The
// plugins bucket also gives the plugins of its own build (Plugins/<name>/<name>.dll), read only under build/<name>.dll
public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Dara/src/.env next to the build (Storage__ApiKeys__0) overrides appsettings.json; a variable of the process wins
        builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, ".env"));

        // read when first used, after every source of the configuration is added
        builder.Services.AddSingleton(services => StorageOptions.Read(
            services.GetRequiredService<IConfiguration>(), services.GetRequiredService<IWebHostEnvironment>()));
        builder.Services.AddSingleton<BuildPluginFiles>();
        builder.Services.AddSingleton<ObjectStore>();
        builder.Services.AddProblemDetails();

        // the server counts the bytes itself (Storage:MaxObjectBytes), the limit of kestrel would cut a higher one at 30 MB
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = null);
        builder.Services.AddExceptionHandler<DiskExceptionHandler>();

        var app = builder.Build();

        app.UseExceptionHandler();
        app.UseMiddleware<ApiKeyMiddleware>();
        app.MapObjectEndpoints();

        app.Run();
    }
}
