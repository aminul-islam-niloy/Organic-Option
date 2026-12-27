using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrganicOption.Common.Contracts;
using OrganicOption.Common.Settings;
using OrganicOption.Infrastructure.Integrations.Email;
using OrganicOption.Infrastructure.Integrations.Identity;
using OrganicOption.Infrastructure.Integrations.Payments;
using OrganicOption.Infrastructure.Integrations.Push;
using OrganicOption.Infrastructure.Integrations.Realtime;
using OrganicOption.Infrastructure.Integrations.Redis;
using OrganicOption.Infrastructure.Integrations.Routing;
using OrganicOption.Infrastructure.Integrations.Storage;
using OrganicOption.Infrastructure.Integrations.Weather;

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
        if (string.Equals(configuration[$"{Sms.SmsOptions.Section}:Provider"], "Test", StringComparison.OrdinalIgnoreCase)) services.AddSingleton<ISmsSender, Sms.TestSmsSender>();
        else services.AddSingleton<ISmsSender, Sms.NoSmsSender>();
        services.AddSingleton<ICodeHasher, CodeHasher>();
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

        // BR-104: weather forecast; without a service the apps show no weather.
        services.Configure<WeatherOptions>(configuration.GetSection(WeatherOptions.Section));
        var weather = configuration.GetSection(WeatherOptions.Section).Get<WeatherOptions>() ?? new WeatherOptions();
        if (string.Equals(weather.Provider, "MetNo", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(weather.BaseUrl, UriKind.Absolute, out var weatherUrl))
            services.AddHttpClient<IWeatherService, MetNoWeatherService>(c =>
            {
                c.BaseAddress = new Uri(weatherUrl.ToString().TrimEnd('/') + "/");
                c.Timeout = TimeSpan.FromMilliseconds(Math.Max(weather.TimeoutMilliseconds, 1000));
                c.DefaultRequestHeaders.UserAgent.ParseAdd(weather.UserAgent);
            });
        else
            services.AddSingleton<IWeatherService, NoWeatherService>();

        var storageProvider = configuration[$"{FileStorageOptions.Section}:Provider"];
        if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IFileStorage, S3FileStorage>();
        else
            services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IPictureStorage, PictureStorage>();
        services.AddSingleton<IPrivateFileLinks, SignedFileLinks>();
        services.Configure<VirusScanOptions>(configuration.GetSection(VirusScanOptions.Section));
        services.AddSingleton<IFileScanner, ClamAvScanner>();
        services.Configure<Backup.BackupOptions>(configuration.GetSection(Backup.BackupOptions.Section));
        services.AddSingleton<IServerBackup, Backup.ServerBackup>();
        if (RedisConnection.IsConfigured(configuration)) services.AddSingleton<IWrongCodes, RedisWrongCodes>();
        else services.AddSingleton<IWrongCodes, MemoryWrongCodes>();

        if (!string.IsNullOrWhiteSpace(configuration[$"{FcmOptions.Section}:ProjectId"]))
        {
            services.AddHttpClient(FcmPushSender.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10))
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    ConnectTimeout = TimeSpan.FromSeconds(5), // then a new try on another connection
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
                    PooledConnectionLifetime = TimeSpan.FromMinutes(10)
                });
            services.AddSingleton<IPushSender, FcmPushSender>();
        }
        else
            services.AddSingleton<IPushSender, NullPushSender>();

        // Push and e-mails go out after the request, in the API and in the worker.
        services.AddSingleton<Background.BackgroundQueue>();
        services.AddSingleton<IBackgroundQueue>(provider => provider.GetRequiredService<Background.BackgroundQueue>());
        services.AddHostedService(provider => provider.GetRequiredService<Background.BackgroundQueue>());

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

        if (RedisConnection.IsConfigured(configuration)) services.AddRedis(withSignalRHub, relayEnabled ? connectionString : null);
        return services;
    }

    /// <summary>
    /// BE-103: what API and worker share over Redis when it is configured, realtime events and "the settings changed".
    /// The output cache and the rate limits belong to the WebApi. Without Redis nothing here is registered.
    /// </summary>
    private static void AddRedis(this IServiceCollection services, bool withSignalRHub, string? relayConnectionString)
    {
        services.AddSingleton<RedisConnection>();
        services.AddHostedService<RedisSettingsListener>();
        services.AddSingleton<IPlatformSettingsBroadcast, RedisSettingsBroadcast>();

        if (withSignalRHub) services.AddHostedService<RedisRealtimeRelay>();
        // While Redis is away: over PostgreSQL to every instance, or (relay off) to the clients of this process only.
        if (!string.IsNullOrWhiteSpace(relayConnectionString))
            services.AddSingleton(provider => ActivatorUtilities.CreateInstance<PostgresRealtimePublisher>(provider, relayConnectionString));
        services.AddSingleton<IRealtimePublisher>(provider =>
        {
            IRealtimePublisher fallback = provider.GetService<PostgresRealtimePublisher>() is { } relay ? relay
                : withSignalRHub ? ActivatorUtilities.CreateInstance<SignalRRealtimePublisher>(provider)
                : new NullRealtimePublisher();
            return ActivatorUtilities.CreateInstance<RedisRealtimePublisher>(provider, fallback);
        });
    }
}
