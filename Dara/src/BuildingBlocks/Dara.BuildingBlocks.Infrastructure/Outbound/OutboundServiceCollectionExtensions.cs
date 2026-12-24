using Dara.BuildingBlocks.Application.Outbound;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Outbound;

public static class OutboundServiceCollectionExtensions
{
    // the policy and the handler of the module with the list Outbound of its own section, so what one module may reach
    // stays closed for another
    public static IServiceCollection AddOutbound(this IServiceCollection services, IConfiguration moduleSection)
    {
        // read now, so a wrong entry stops the start of the module
        var policy = new OutboundAddressPolicy(OutboundOptions.Read(moduleSection.GetSection("Outbound")));

        services.AddSingleton(policy);
        services.AddSingleton<IOutboundAddressPolicy>(policy);
        services.AddSingleton<OutboundHttpHandlerFactory>();
        return services;
    }
}
