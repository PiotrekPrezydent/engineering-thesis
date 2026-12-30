using System.Reflection;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Mediation.Decorators;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.BuildingBlocks.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;

public static class HandlersRegistration
{
    private static readonly Type[] HandlerInterfaces =
    [
        typeof(ICommandHandler<>),
        typeof(ICommandHandler<,>),
        typeof(IQueryHandler<,>),
        typeof(IDomainEventNotificationHandler<>),
        typeof(IIntegrationEventHandler<>)
    ];

    // every handler of the module; a command runs inside one unit of work and is logged with its outcome
    public static IServiceCollection AddModuleHandlers(this IServiceCollection services, Assembly application)
    {
        services.AddScoped<IHandlersResolver, HandlersResolver>();

        foreach (var handlerInterface in HandlerInterfaces)
        {
            foreach (var handler in application.GetImplementationsOfOpenGeneric(handlerInterface))
                services.AddTransient(handler.Interface, handler.Implementation);
        }

        services.AddTypeWiseDecorator(typeof(CommandHandlerUnitOfWorkDecorator<,>));
        services.AddTypeWiseDecorator(typeof(CommandHandlerUnitOfWorkDecorator<>));
        services.AddTypeWiseDecorator(typeof(CommandHandlerLoggingDecorator<,>));
        services.AddTypeWiseDecorator(typeof(CommandHandlerLoggingDecorator<>));

        return services;
    }
}
