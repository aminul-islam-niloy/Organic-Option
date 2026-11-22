using OrganicOption.Application;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Persistence;
using OrganicOption.Shared.Contracts;
using OrganicOption.Worker;
using Serilog;

// Separate process for scheduled jobs (CodePack Studio worker pattern). Several replicas are safe: each job takes a
// PostgreSQL advisory lock per tick. Realtime (SignalR) is not available here; users still get FCM push and the apps
// refetch on reconnect. Add a Redis backplane to relay realtime events from the worker (tracker BE-100).
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddApplication();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddIntegrations(builder.Configuration, withSignalRHub: false);
builder.Services.AddSingleton<ICurrentUserService, SystemCurrentUser>();
builder.Services.AddSingleton<IAppUrls, WorkerAppUrls>();
builder.Services.AddWorkerJobs();

await builder.Build().RunAsync();
