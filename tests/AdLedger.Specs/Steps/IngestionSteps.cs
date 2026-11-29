using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AdLedger.Core.Ingestion;
using AdLedger.Data.Ingestion;
using AdLedger.Data.Sql;
using AdLedger.Specs.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Xunit;

namespace AdLedger.Specs.Steps;

[Binding]
public sealed class IngestionSteps
{
    private const int NorthwindTenantId = 1;

    private readonly IngestionRunner _runner;
    private Guid _batchId;
    private Guid _replayedBatchId;
    private long _baselineVersion;
    private decimal _baselineSpend;
    private int _lastInserted;
    private int _lastDuplicate;

    public IngestionSteps()
    {
        var services = SpecContext.Api.Services;
        _runner = new IngestionRunner(
            services.GetRequiredService<ITenantConnectionFactory>(),
            services.GetRequiredService<ISqlConnectionFactory>(),
            new StubPublisherFeed());
    }

    [When(@"I sign in as (.*) and POST a sync for the Northwind google source from (\S+) to (\S+)")]
    public async Task WhenISignInAndQueueASync(string email, string from, string to)
    {
        await SpecContext.SignInAsync(email);
        SpecContext.Response = await QueueAsync(await NorthwindGoogleSourceIdAsync(), from, to);
    }

    private async Task<HttpResponseMessage> QueueAsync(int sourceId, string from, string to)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/sources/{sourceId}/sync")
        {
            Content = JsonContent.Create(new { from, to }),
        };
        request.Headers.Add(SpecContext.HeaderName, SpecContext.HeaderValue);
        return await SpecContext.Client.SendAsync(request);
    }

    /// <summary>
    /// Resolved through the API as Northwind's own administrator, exactly as a
    /// browser would: another tenant's source id must not be assumed.
    /// </summary>
    private static async Task<int> NorthwindGoogleSourceIdAsync()
    {
        using var client = SpecContext.Api.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true,
            AllowAutoRedirect = false,
        });

        using (var login = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
               {
                   Content = JsonContent.Create(new { email = "admin@northwind.test", password = SqlServerFixture.SeedPassword }),
               })
        {
            login.Headers.Add(SpecContext.HeaderName, SpecContext.HeaderValue);
            var response = await client.SendAsync(login);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var body = await client.GetStringAsync("/api/v1/sources");
        using var document = JsonDocument.Parse(body);
        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
        {
            if (item.GetProperty("publisher").GetString() == "google")
            {
                return item.GetProperty("sourceId").GetInt32();
            }
        }

        throw new InvalidOperationException("Northwind has no google source.");
    }

    [When(@"I run the ingestion for the queued batch")]
    public async Task WhenIRunTheIngestionForTheQueuedBatch()
    {
        var body = await SpecContext.BodyAsync();
        _batchId = JsonDocument.Parse(body).RootElement.GetProperty("batchId").GetGuid();
        var counts = await RunAsync(_batchId);
        _lastInserted = counts.Inserted;
        _lastDuplicate = counts.Duplicate;
    }

    [Then(@"the batch reports (\d+) inserted rows")]
    public void ThenTheBatchReportsInsertedRows(int expected) => Assert.Equal(expected, _lastInserted);

    [Then(@"the tenant data version is (\d+)")]
    public async Task ThenTheTenantDataVersionIs(long expected)
    {
        Assert.Equal(expected, await DataVersionAsync());
    }

    [Then(@"the stored spend for the batch range is positive")]
    public async Task ThenTheStoredSpendIsPositive()
    {
        var spend = await StoredSpendAsync(new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 22));
        Assert.True(spend > 0m, $"Expected merged spend above zero, found {spend}.");
    }

    [When(@"I record the data version and stored spend")]
    public async Task WhenIRecordTheDataVersionAndStoredSpend()
    {
        _baselineVersion = await DataVersionAsync();
        _baselineSpend = await StoredSpendAsync(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 7));
        Assert.True(_baselineSpend > 0m, "The first run must store spend before idempotency is asserted.");
    }

    [When(@"I queue and run the same range again")]
    public async Task WhenIQueueAndRunTheSameRangeAgain()
    {
        var response = await QueueAsync(await NorthwindGoogleSourceIdAsync(), "2026-10-01", "2026-10-07");
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        _replayedBatchId = JsonDocument.Parse(body).RootElement.GetProperty("batchId").GetGuid();

        var counts = await RunAsync(_replayedBatchId);
        _lastDuplicate = counts.Duplicate;
    }

    [Then(@"the replayed batch reports (\d+) duplicate rows")]
    public void ThenTheReplayedBatchReportsDuplicateRows(int expected) => Assert.Equal(expected, _lastDuplicate);

    [Then(@"the data version and stored spend did not change")]
    public async Task ThenNothingChanged()
    {
        Assert.Equal(_baselineVersion, await DataVersionAsync());
        Assert.Equal(_baselineSpend, await StoredSpendAsync(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 7)));
    }

    private async Task<MergeCounts> RunAsync(Guid batchId)
    {
        var work = await ReadWorkAsync(batchId);
        return await _runner.RunAsync(work);
    }

    private async Task<BatchWork> ReadWorkAsync(Guid batchId)
    {
        await using var connection = await SpecContext.Fixture.OpenOwnerAsync(NorthwindTenantId);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT b.BatchId, b.TenantId, b.SourceId, s.Publisher, s.ExternalAccountId, b.DateFrom, b.DateTo
            FROM dbo.IngestBatch b
            JOIN dbo.DataSource s ON s.TenantId = b.TenantId AND s.SourceId = b.SourceId
            WHERE b.BatchId = @BatchId;
            """;
        command.Parameters.Add(new SqlParameter("@BatchId", batchId));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), $"No batch {batchId}.");

        return new BatchWork(
            reader.GetGuid(0),
            reader.GetInt32(1),
            reader.GetInt32(2),
            reader.GetString(3),
            reader.GetString(4),
            DateOnly.FromDateTime(reader.GetDateTime(5)),
            DateOnly.FromDateTime(reader.GetDateTime(6)));
    }

    private async Task<long> DataVersionAsync()
    {
        await using var connection = await SpecContext.Fixture.OpenOwnerAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DataVersion FROM dbo.Tenant WHERE TenantId = @TenantId;";
        command.Parameters.Add(new SqlParameter("@TenantId", NorthwindTenantId));
        return Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private async Task<decimal> StoredSpendAsync(DateOnly from, DateOnly to)
    {
        await using var connection = await SpecContext.Fixture.OpenOwnerAsync(NorthwindTenantId);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COALESCE(SUM(m.Spend), 0)
            FROM dbo.FactDimension d
            JOIN dbo.FactMetric m ON m.MetricId = d.MetricId
            WHERE d.StatDate BETWEEN @From AND @To;
            """;
        command.Parameters.Add(new SqlParameter("@From", from.ToDateTime(TimeOnly.MinValue)));
        command.Parameters.Add(new SqlParameter("@To", to.ToDateTime(TimeOnly.MinValue)));
        return Convert.ToDecimal(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Stands in for the HTTP adapters: the same deterministic rows on every
    /// call, which is what makes a replay prove idempotency.
    /// </summary>
    private sealed class StubPublisherFeed : IPublisherFeed
    {
        public Task<FeedResult> FetchAsync(
            string publisher, string externalAccountId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        {
            var rows = new List<FeedRow>();
            for (var campaign = 1; campaign <= 3; campaign++)
            {
                for (var ad = 1; ad <= 4; ad++)
                {
                    for (var date = from; date <= to; date = date.AddDays(1))
                    {
                        for (byte device = 1; device <= 3; device++)
                        {
                            var seed = campaign * 1000 + ad * 100 + date.DayNumber % 97 + device;
                            rows.Add(new FeedRow(
                                $"cmp-{campaign}",
                                $"ad-{campaign}-{ad}",
                                $"Ad {campaign}-{ad}",
                                date,
                                device,
                                Impressions: 1_000 + seed,
                                Clicks: 40 + seed % 30,
                                Spend: 10m + seed % 90 + 0.25m,
                                Conversions: 2 + seed % 5,
                                Revenue: 100m + seed % 400,
                                SourceUpdatedAt: DateTime.SpecifyKind(
                                    date.ToDateTime(new TimeOnly(6, 0)), DateTimeKind.Utc)));
                        }
                    }
                }
            }

            return Task.FromResult(new FeedResult(rows, Rejected: 0, Pages: 1));
        }
    }
}
