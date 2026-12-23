using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Common.Contracts;
using OrganicOption.Infrastructure.Integrations.Email;
using OrganicOption.Infrastructure.Integrations.Identity;
using OrganicOption.Infrastructure.Integrations.Payments;
using OrganicOption.Infrastructure.Integrations.Push;
using OrganicOption.Infrastructure.Integrations.Realtime;
using OrganicOption.Infrastructure.Integrations.Routing;
using OrganicOption.Infrastructure.Integrations.Storage;

namespace OrganicOption.Infrastructure.Integrations;

public static class DependencyInjection
{
    /// <param name="withSignalRHub">true in the WebApi (hub available), false in the worker.</param>
    public static IServiceCollection AddIntegrations(this IServiceCollection services, IConfiguration configuration, bool withSignalRHub)
    {
        services.Configure<KeycloakOptions>(configuration.GetSection(KeycloakOptions.Section));
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.Section));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.Section));
        services.Configure<StripeOptions>(configuration.GetSection(StripeOptions.Section));
        services.Configure<FcmOptions>(configuration.GetSection(FcmOptions.Section));

        services.AddHttpClient<IIdentityProvider, KeycloakIdentityProvider>(c => c.Timeout = TimeSpan.FromSeconds(20));
        services.AddSingleton<IPaymentGateway, StripePaymentGateway>();
        services.Configure<SslCommerzOptions>(configuration.GetSection(SslCommerzOptions.Section));
        services.AddHttpClient<IMobileBankingGateway, SslCommerzGateway>(c => c.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<IPdfTableRenderer, Reports.SkiaPdfTableRenderer>();
        services.AddSingleton<IAgreementPdfRenderer, Reports.SkiaAgreementPdfRenderer>();

        // BR-78: road routes from our own OSRM; straight lines when it is not configured or down.
        services.Configure<RoutingOptions>(configuration.GetSection(RoutingOptions.Section));
        var routing = configuration.GetSection(RoutingOptions.Section).Get<RoutingOptions>() ?? new RoutingOptions();
        if (string.Equals(routing.Provider, "Osrm", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(routing.BaseUrl, UriKind.Absolute, out var routerUrl))
            services.AddHttpClient<IRoutingService, OsrmRoutingService>(c =>
            {
                c.BaseAddress = new Uri(routerUrl.ToString().TrimEnd('/') + "/");
                c.Timeout = TimeSpan.FromMilliseconds(Math.Max(routing.TimeoutMilliseconds, 500));
            });
        else
            services.AddSingleton<IRoutingService, StraightLineRoutingService>();

        var storageProvider = configuration[$"{FileStorageOptions.Section}:Provider"];
        if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IFileStorage, S3FileStorage>();
        else
            services.AddSingleton<IFileStorage, LocalFileStorage>();

        if (!string.IsNullOrWhiteSpace(configuration[$"{FcmOptions.Section}:ProjectId"]))
            services.AddHttpClient<IPushSender, FcmPushSender>();
        else
            services.AddSingleton<IPushSender, NullPushSender>();

        // Realtime: the API publishes to its own hub; the worker relays through PostgreSQL NOTIFY and every API
        // instance forwards to its clients (BE-100, ADR-17). "Realtime:Relay" = Postgres (default) | None.
        var relayEnabled = !string.Equals(configuration["Realtime:Relay"], "None", StringComparison.OrdinalIgnoreCase);
        var connectionString = configuration.GetConnectionString("CoreDatabase");
        if (withSignalRHub)
        {
            services.AddSingleton<IRealtimePublisher, SignalRRealtimePublisher>();
            if (relayEnabled && !string.IsNullOrWhiteSpace(connectionString))
                services.AddHostedService(provider => ActivatorUtilities.CreateInstance<PostgresRealtimeRelay>(provider, connectionString));
        }
        else if (relayEnabled && !string.IsNullOrWhiteSpace(connectionString))
            services.AddSingleton<IRealtimePublisher>(provider => ActivatorUtilities.CreateInstance<PostgresRealtimePublisher>(provider, connectionString));
        else
            services.AddSingleton<IRealtimePublisher, NullRealtimePublisher>();

        return services;
    }
}
