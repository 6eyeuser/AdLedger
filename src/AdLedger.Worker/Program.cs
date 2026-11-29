using AdLedger.Core.Ingestion;
using AdLedger.Data;
using AdLedger.Data.Ingestion;
using AdLedger.Data.Repositories;
using AdLedger.Data.Sql;
using AdLedger.Worker;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Formatting.Compact;

EnvFile.LoadFrom(AppContext.BaseDirectory);

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Services.AddSerilog(logger => logger
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("service", "AdLedger.Worker")
    .WriteTo.Console(new CompactJsonFormatter())
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine("logs", "worker-.json"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        shared: true));

var rawConnection = builder.Configuration.GetConnectionString("App")
    ?? "Server=localhost,1433;Database=AdLedger;User Id=adledger_app;TrustServerCertificate=true;Encrypt=false";
var connectionBuilder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(rawConnection);
if (string.IsNullOrEmpty(connectionBuilder.Password))
{
    connectionBuilder.Password = Environment.GetEnvironmentVariable("SQL_APP_PASSWORD") ?? string.Empty;
}

if (string.IsNullOrEmpty(connectionBuilder.Password))
{
    throw new InvalidOperationException("No database password. Set SQL_APP_PASSWORD (see .env.example).");
}

var connectionString = connectionBuilder.ConnectionString;

builder.Services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(connectionString));
builder.Services.AddSingleton<ITenantConnectionFactory>(new TenantConnectionFactory(connectionString));
builder.Services.AddScoped<IngestionRepository>();
builder.Services.AddSingleton<IPublisherFeed>(provider => new HttpPublisherFeed(
    new HttpClient
    {
        BaseAddress = new Uri(builder.Configuration["MockPublisher:BaseUrl"] ?? "http://127.0.0.1:8081/"),
        Timeout = TimeSpan.FromSeconds(30),
    },
    provider.GetRequiredService<ILogger<HttpPublisherFeed>>()));
builder.Services.AddScoped<IngestionRunner>();
builder.Services.AddHostedService<IngestionWorker>();

var host = builder.Build();
host.Run();

internal sealed class IngestionWorker(
    IServiceScopeFactory scopes,
    ISqlConnectionFactory connections,
    ILogger<IngestionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var owner = await connections.OpenAsync(stoppingToken);
                var tenants = await owner.QueryAsync<int>(
                    new CommandDefinition("SELECT TenantId FROM dbo.Tenant ORDER BY TenantId;", cancellationToken: stoppingToken));

                foreach (var tenantId in tenants)
                {
                    using var scope = scopes.CreateScope();
                    var repository = scope.ServiceProvider.GetRequiredService<IngestionRepository>();
                    var runner = scope.ServiceProvider.GetRequiredService<IngestionRunner>();

                    foreach (var work in await repository.ClaimableAsync(tenantId, stoppingToken))
                    {
                        try
                        {
                            var counts = await runner.RunAsync(work, stoppingToken);
                            logger.LogInformation(
                                "batch_merged tenantId={TenantId} batchId={BatchId} received={Received} inserted={Inserted} changed={Changed} unchanged={Unchanged} duplicate={Duplicate} stale={Stale} rejected={Rejected} dataVersion={DataVersion}",
                                tenantId, work.BatchId, counts.Received, counts.Inserted, counts.Changed,
                                counts.Unchanged, counts.Duplicate, counts.Stale, counts.Rejected, counts.DataVersion);
                        }
                        catch (Exception exception) when (exception is not OperationCanceledException)
                        {
                            logger.LogError(exception,
                                "batch_failed tenantId={TenantId} batchId={BatchId} requeuedAfterMinutes=10",
                                tenantId, work.BatchId);
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "worker_poll_failed");
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
