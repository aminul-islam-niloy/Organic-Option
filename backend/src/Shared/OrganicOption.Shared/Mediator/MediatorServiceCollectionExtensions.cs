using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace OrganicOption.Shared.Mediator;

public static class MediatorServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="DefaultMediator"/> and scans the assemblies for request handlers and
    /// FluentValidation validators.
    /// </summary>
    public static IServiceCollection AddMediator(this IServiceCollection services, params Assembly[] assemblies)
    {
        if (assemblies is null || assemblies.Length == 0)
            throw new ArgumentException("At least one assembly must be provided", nameof(assemblies));

        services.AddScoped<IMediator, DefaultMediator>();

        var types = assemblies.SelectMany(SafeGetTypes)
            .Where(t => !t.IsAbstract && !t.IsInterface && !t.IsGenericTypeDefinition)
            .ToList();

        var handlers = types.SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
                .Select(i => (Interface: i, Implementation: t)))
            .ToList();

        if (handlers.Count == 0)
            throw new InvalidOperationException("No request handlers found in the specified assemblies.");

        foreach (var (iface, impl) in handlers)
            services.AddScoped(iface, impl);

        foreach (var (iface, impl) in types.SelectMany(t => t.GetInterfaces()
                     .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
                     .Select(i => (Interface: i, Implementation: t))))
        {
            services.AddScoped(iface, impl);
        }

        return services;
    }

    private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null)!; }
    }
}
