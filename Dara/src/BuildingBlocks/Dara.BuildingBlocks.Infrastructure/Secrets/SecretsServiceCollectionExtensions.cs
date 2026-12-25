using Dara.BuildingBlocks.Application.Secrets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Secrets;

public static class SecretsServiceCollectionExtensions
{
    // the whole configuration, not the section of the module: every module uses the same keys
    public static IServiceCollection AddSecretProtection(this IServiceCollection services, IConfiguration configuration)
    {
        // created now, so a missing or wrong key stops the start of the module
        var protector = new AesGcmSecretProtector(new SecretKeyRing(SecretProtectionOptions.Read(configuration)));

        services.AddSingleton<ISecretProtector>(protector);
        return services;
    }
}
