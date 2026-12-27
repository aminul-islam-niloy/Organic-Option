using OrganicOption.Application;
using OrganicOption.Application.ApplicationLogic.IdentityLogic.Command;
using OrganicOption.Infrastructure.Integrations;
using OrganicOption.Infrastructure.Persistence;
using OrganicOption.Shared.Contracts;
using OrganicOption.Worker;
using Serilog;

// Separate process for scheduled jobs (CodePack Studio worker pattern). Several replicas are safe: each job takes a
// PostgreSQL advisory lock per tick. There is no SignalR hub here: realtime events are relayed to the API over
// PostgreSQL NOTIFY (PostgresRealtimePublisher, BE-100 / ADR-17); users also get FCM push.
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

var app = builder.Build();
// "OrganicOption.Worker restore-files <folder>": puts the files of a backup back into the storage and ends (docs/10-server.md).
if (args is ["restore-files", var folder])
{
    var put = await app.Services.GetRequiredService<OrganicOption.Common.Contracts.IServerBackup>().RestoreFilesAsync(folder, CancellationToken.None);
    Console.WriteLine($"{put} file(s) put back.");
    return;
}
await app.RunAsync();
