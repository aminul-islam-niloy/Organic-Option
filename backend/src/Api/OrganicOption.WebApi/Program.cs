using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using OrganicOption.Application;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Integrations.Realtime;
using OrganicOption.Infrastructure.Persistence;
using OrganicOption.Shared.Middlewares;
using OrganicOption.WebApi.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

// ---- layers (reference order: application, identity, persistence)
builder.Services.AddApplication();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddIntegrations(builder.Configuration, withSignalRHub: true);
builder.Services.AddSingleton<IAppUrls, ConfiguredAppUrls>();

// ---- web
builder.Services.AddControllers().AddJsonOptions(options =>
{
    // CodePack-style enums on the wire: snake_case strings, identical to the database values.
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(ApiSetup.EnumNaming));
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
});
builder.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(ApiSetup.EnumNaming)));
builder.Services.AddKeycloakAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApiCors(builder.Configuration);
builder.Services.AddApiDocumentation();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });
// Scheduled jobs (dispatch, expiry, retention) run in the separate OrganicOption.Worker process.

var app = builder.Build();

// Local development convenience: apply EF migrations at startup (Database:MigrateOnStartup).
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<CoreDbContext>().Database.MigrateAsync();
}

app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto });
app.UseCustomExceptionHandler();
// en / bn request culture from X-Locale or Accept-Language (FluentValidation built-in messages follow it).
var cultures = new[] { "en", "bn" };
var localization = new RequestLocalizationOptions().SetDefaultCulture("en").AddSupportedCultures(cultures).AddSupportedUICultures(cultures);
localization.RequestCultureProviders.Insert(0, new CustomRequestCultureProvider(ctx =>
{
    var requested = OrganicOption.Shared.Localization.RequestLocale.From(ctx);
    return Task.FromResult<ProviderCultureResult?>(requested is null ? null
        : new ProviderCultureResult(requested.StartsWith("bn", StringComparison.OrdinalIgnoreCase) ? "bn" : "en"));
}));
app.UseRequestLocalization(localization);
app.UseSerilogRequestLogging();

app.UseOpenApi();
app.UseSwaggerUi(settings => settings.Path = "/api");

var uploadsRoot = Path.Combine(app.Environment.ContentRootPath, builder.Configuration["AwsSettings:LocalRootPath"] ?? "wwwroot/uploads");
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(uploadsRoot), RequestPath = "/uploads" });

app.UseCors("CorsPolicy");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>(NotificationHub.Path);
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting().AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).DisableRateLimiting().AllowAnonymous();

app.Run();

public partial class Program;
