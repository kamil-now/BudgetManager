using BudgetManager.Application.Security;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetManager.Application.Configuration;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection UseMediator(this IServiceCollection services)
    {
        services.AddScoped<IMediator, Mediator>();
        services.AddScoped<IRequestAuthorizer, RequestAuthorizer>();
        var assembly = typeof(IAssemblyMarker).Assembly;
        var handlerTypes = assembly.GetTypes()
          .Where(t => !t.IsAbstract && !t.IsInterface)
          .Where(t => t.GetInterfaces().Any(IsHandler));

        foreach (var handlerType in handlerTypes)
        {
            foreach (var handlerInterface in handlerType.GetInterfaces().Where(IsHandler))
            {
                services.AddScoped(handlerInterface, handlerType);
            }
        }

        return services;

        static bool IsHandler(Type i) => i.IsGenericType
            && (i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) || i.GetGenericTypeDefinition() == typeof(IRequestHandler<>));
    }
}
