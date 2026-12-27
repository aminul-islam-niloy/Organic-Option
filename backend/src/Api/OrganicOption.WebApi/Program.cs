using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using OrganicOption.Application;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Integrations.Realtime;
using OrganicOption.Infrastructure.Integrations.Redis;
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
builder.Services.AddControllers(o => o.ModelBinderProviders.Insert(0, new SnakeCaseEnumModelBinderProvider())).AddJsonOptions(options =>
{
    // CodePack-style enums on the wire: snake_case strings, identical to the database values.
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(ApiSetup.EnumNaming));
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
});
builder.Services.AddOptions<Microsoft.AspNetCore.Mvc.JsonOptions>().Configure<OrganicOption.Common.Contracts.IPrivateFileLinks>((options, links) =>
    options.JsonSerializerOptions.TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver { Modifiers = { Hardening.PrivateLinks(links) } });
builder.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(ApiSetup.EnumNaming)));
builder.Services.AddKeycloakAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApiCors(builder.Configuration);
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));
builder.Services.AddHttpsRedirection(options => options.HttpsPort = builder.Configuration.GetValue("Security:HttpsPort", 443));
builder.Services.AddApiDocumentation();
builder.Services.AddResponsePerformance(builder.Configuration);
var healthChecks = builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });
if (RedisConnection.IsConfigured(builder.Configuration)) healthChecks.AddCheck<RedisHealthCheck>("redis", tags: new[] { "ready" });
// Scheduled jobs (dispatch, expiry, retention) run in the separate OrganicOption.Worker process.

var app = builder.Build();

// Local development convenience: apply EF migrations at startup (Database:MigrateOnStartup).
// Skipped when NSwag loads the app to generate the OpenAPI document during a build (no database side effects).
var isNSwagGeneration = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name?.Contains("nswag", StringComparison.OrdinalIgnoreCase) == true;
if (app.Environment.IsProduction() && !isNSwagGeneration && ProductionCheck.Problems(app.Configuration) is { Count: > 0 } problems)
    throw new InvalidOperationException("The API does not start in Production with these settings:" + string.Concat(problems.Select(p => Environment.NewLine + "- " + p)));
if (app.Configuration.GetValue("Database:MigrateOnStartup", false) && !isNSwagGeneration)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CoreDbContext>();
    await db.Database.MigrateAsync();
    // Encrypt personal data written before column encryption existed (idempotent).
    var encrypted = await scope.ServiceProvider.GetRequiredService<OrganicOption.Infrastructure.Persistence.Security.FieldProtector>().EncryptExistingAsync(db);
    if (encrypted > 0) app.Logger.LogInformation("Encrypted {Count} existing personal-data value(s)", encrypted);
    var shortened = await scope.ServiceProvider.GetRequiredService<OrganicOption.Infrastructure.Persistence.Conventions.FileAddresses>().ShortenExistingAsync(db);
    if (shortened > 0) app.Logger.LogInformation("Stored {Count} file address(es) without the name of the server", shortened);
}

app.UseForwardedHeaders(Hardening.Proxy(app.Configuration));
if (app.Configuration.GetValue("Security:RequireHttps", false))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseSecurityHeaders();
app.UseResponseCompression();
// Outside the error handler, so that the log shows the status the caller got (401, 409, 499), not 500.
app.UseSerilogRequestLogging();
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

if (app.Configuration.GetValue("Security:ShowApiDocs", true))
{
    app.UseOpenApi();
    app.UseSwaggerUi(settings => settings.Path = "/api");
}

var uploadsRoot = Path.Combine(app.Environment.ContentRootPath, builder.Configuration["AwsSettings:LocalRootPath"] ?? "wwwroot/uploads");
Directory.CreateDirectory(uploadsRoot);
// Signatures, photos of a hand-over (BR-102) and pictures of complaints and customer service (BR-126) are private: only their own endpoints give them out.
app.UseWhen(ctx => OrganicOption.Common.Contracts.PrivateFolders.All.Any(folder => ctx.Request.Path.StartsWithSegments($"/uploads/{folder}")),
    branch => branch.Run(ctx => { ctx.Response.StatusCode = StatusCodes.Status404NotFound; return Task.CompletedTask; }));
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(uploadsRoot), RequestPath = "/uploads" });

app.UseCors("CorsPolicy");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseOutputCache();

app.MapControllers();
app.MapHub<NotificationHub>(NotificationHub.Path);
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting().AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).DisableRateLimiting().AllowAnonymous();

app.Run();

public partial class Program;
