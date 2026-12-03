using Microsoft.Extensions.DependencyInjection;
using MediatR;
using FluentValidation;
using ETC.Database.Application.Behaviors;

namespace ETC.Database.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var applicationAssembly = typeof(ApplicationServiceCollectionExtensions).Assembly;

        RegisterValidatorsFromAssembly(services, applicationAssembly);
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(applicationAssembly);
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        return services;
    }

    private static void RegisterValidatorsFromAssembly(IServiceCollection services, System.Reflection.Assembly assembly)
    {
        var validatorTypes = assembly.DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .Select(type => type.AsType())
            .SelectMany(implementationType => implementationType.GetInterfaces()
                .Where(serviceType => serviceType.IsGenericType &&
                                      serviceType.GetGenericTypeDefinition() == typeof(IValidator<>))
                .Select(serviceType => new { ServiceType = serviceType, ImplementationType = implementationType }));

        foreach (var validator in validatorTypes)
            services.AddScoped(validator.ServiceType, validator.ImplementationType);
    }
}
