using AdLedger.Specs.Infrastructure;
using Microsoft.Data.SqlClient;
using Reqnroll;
using Xunit;

namespace AdLedger.Specs.Steps;

[Binding]
public sealed class TenantIsolationSteps
{
    private int _northwindCampaigns;
    private int _bluepeakCampaigns;
    private SqlException? _insertError;

    [Given(@"the database is seeded with Northwind Media and Bluepeak Agency")]
    public void GivenTheDatabaseIsSeeded()
    {
        // Hooks seeded both tenants before the run; nothing to arrange per scenario.
    }

    [Given(@"I am signed in to Northwind Media as an Admin")]
    public async Task GivenIAmSignedIn()
    {
        await SpecContext.SignInAsync("admin@northwind.test");
    }

    [Given(@"a campaign belongs to Bluepeak Agency")]
    public async Task GivenACampaignBelongsToBluepeak()
    {
        await using var connection = await SpecContext.Fixture.OpenOwnerAsync(2);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT TOP 1 CampaignId FROM dbo.Campaign ORDER BY CampaignId;";
        SpecContext.BluepeakCampaignId = Convert.ToInt32(await command.ExecuteScalarAsync());
        Assert.True(SpecContext.BluepeakCampaignId > 0);
    }

    [When(@"I request that campaign")]
    public async Task WhenIRequestThatCampaign()
    {
        await SpecContext.SendAsync(HttpMethod.Get, $"/api/v1/campaigns/{SpecContext.BluepeakCampaignId}");
    }

    [Then(@"the response status is (.*)")]
    public async Task ThenTheResponseStatusIs(int status)
    {
        Assert.NotNull(SpecContext.StatusCode);
        var body = await SpecContext.BodyAsync();
        Assert.True(
            status == (int)SpecContext.StatusCode!.Value,
            $"Expected status {status}, got {(int)SpecContext.StatusCode.Value}. Body: {body}");
    }

    [Then(@"a resource_not_visible warning is logged")]
    public void ThenAResourceNotVisibleWarningIsLogged()
    {
        Assert.Contains(
            CapturingLoggerProvider.Instance.Messages,
            message => message.Contains("resource_not_visible", StringComparison.Ordinal));
    }

    [When(@"the application login queries campaigns as Northwind Media")]
    public async Task WhenTheApplicationLoginQueriesCampaigns()
    {
        await using (var own = await SpecContext.Fixture.OpenAppAsync(1))
        {
            await using var command = own.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM dbo.Campaign;";
            _northwindCampaigns = Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        await using var connection = await SpecContext.Fixture.OpenAppAsync(1);
        await using var otherTenant = connection.CreateCommand();
        otherTenant.CommandText = "SELECT COUNT(*) FROM dbo.Campaign WHERE TenantId = 2;";
        _bluepeakCampaigns = Convert.ToInt32(await otherTenant.ExecuteScalarAsync());
    }

    [Then(@"it sees (.*) campaigns for Northwind Media")]
    public void ThenItSeesNorthwindCampaigns(int expected)
    {
        Assert.Equal(expected, _northwindCampaigns);
    }

    [Then(@"it sees no campaigns for Bluepeak Agency")]
    public void ThenItSeesNoBluepeakCampaigns()
    {
        Assert.Equal(0, _bluepeakCampaigns);
    }

    [When(@"the application login inserts a campaign for Bluepeak Agency while set to Northwind Media")]
    public async Task WhenTheApplicationLoginInsertsACrossTenantCampaign()
    {
        int bluepeakSourceId;
        await using (var owner = await SpecContext.Fixture.OpenOwnerAsync(2))
        {
            await using var command = owner.CreateCommand();
            command.CommandText = "SELECT TOP 1 SourceId FROM dbo.DataSource WHERE TenantId = 2 ORDER BY SourceId;";
            bluepeakSourceId = Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        await using var connection = await SpecContext.Fixture.OpenAppAsync(1);
        try
        {
            await using var insert = connection.CreateCommand();
            insert.CommandText = """
                INSERT INTO dbo.Campaign (TenantId, SourceId, ExternalId, Name)
                VALUES (2, @SourceId, 'cmp-forged', 'Forged cross-tenant campaign');
                """;
            insert.Parameters.Add(new SqlParameter("@SourceId", bluepeakSourceId));
            await insert.ExecuteNonQueryAsync();
        }
        catch (SqlException exception)
        {
            _insertError = exception;
        }
    }

    [Then(@"SQL Server rejects it with a block predicate error")]
    public void ThenSqlServerRejectsIt()
    {
        Assert.NotNull(_insertError);
        Assert.Contains("block predicate", _insertError!.Message, StringComparison.OrdinalIgnoreCase);
    }
}
