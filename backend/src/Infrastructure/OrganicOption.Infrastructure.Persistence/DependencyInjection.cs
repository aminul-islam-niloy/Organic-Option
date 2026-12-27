using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrganicOption.Common.Contracts;

namespace OrganicOption.Infrastructure.Persistence;

public static class DependencyInjection
{
    public const string ConnectionStringName = "CoreDatabase";

    /// <summary>Registers <see cref="CoreDbContext"/> on PostgreSQL + PostGIS (reference: AddPersistence).</summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddSingleton(Security.FieldProtector.FromConfiguration(configuration));
        services.AddSingleton(provider => new Conventions.FileAddresses(provider.GetService<IFileStorage>()?.PublicBaseUrl));
        services.TryAddSingleton<IPublicCache, NullPublicCache>();
        services.AddScoped<PublicCacheInvalidationInterceptor>();
        services.AddScoped<OrderStatusRealtimeInterceptor>();
        services.AddDbContext<CoreDbContext>((provider, options) =>
        {
            Configure(options, connectionString);
            options.AddInterceptors(
                provider.GetRequiredService<PublicCacheInvalidationInterceptor>(),
                provider.GetRequiredService<OrderStatusRealtimeInterceptor>());
        });
        services.AddScoped<ICoreDbContext>(provider => provider.GetRequiredService<CoreDbContext>());
        return services;
    }

    internal static void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.UseNetTopologySuite();
            npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
            npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "config");
        });
    }
}

/// <summary>Readiness check: the pod is ready only while it can reach PostgreSQL (reference DatabaseHealthCheck).</summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly CoreDbContext _dbContext;

    public DatabaseHealthCheck(CoreDbContext dbContext) => _dbContext = dbContext;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Cannot connect to the database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database check failed.", ex);
        }
    }
}

/// <summary>
/// Design-time factory for <c>dotnet ef</c>. Reads <c>ConnectionStrings__CoreDatabase</c> from the environment or the
/// WebApi appsettings/user-secrets; migrations can be generated without a reachable database.
/// </summary>
public sealed class CoreDbContextFactory : IDesignTimeDbContextFactory<CoreDbContext>
{
    public CoreDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable($"ConnectionStrings__{DependencyInjection.ConnectionStringName}")
            ?? "Host = localhost; Database = OrganicOption_Dev; Port = 5432; Username = organic_system; Password = design-time";
        var builder = new DbContextOptionsBuilder<CoreDbContext>();
        DependencyInjection.Configure(builder, connectionString);
        return new CoreDbContext(builder.Options);
    }
}
