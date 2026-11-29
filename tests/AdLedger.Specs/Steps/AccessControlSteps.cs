using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using AdLedger.Specs.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Xunit;

namespace AdLedger.Specs.Steps;

[Binding]
public sealed class AccessControlSteps
{
    private bool _allowed;
    private string TestContextProfile = string.Empty;
    private readonly List<HttpStatusCode> _loginStatuses = [];

    [When(@"the (.*) policy is evaluated for (.*)")]
    public async Task WhenThePolicyIsEvaluatedFor(string policy, string email)
    {
        string role;
        int tenantId;
        await using (var connection = await SpecContext.Fixture.OpenOwnerAsync())
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT Role, TenantId FROM dbo.AppUser WHERE Email = @Email;";
            command.Parameters.Add(new Microsoft.Data.SqlClient.SqlParameter("@Email", email));
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync(), $"No seeded user {email}.");
            role = reader.GetString(0);
            tenantId = reader.GetInt32(1);
        }

        // The API reads the role from the short "role" claim (see JwtBearer's
        // RoleClaimType), so the test principal must use the same claim type.
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("email", email),
                new Claim("role", role),
                new Claim("tenantId", tenantId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ],
            authenticationType: "Specs",
            nameType: "email",
            roleType: "role"));

        var authorization = SpecContext.Api.Services.GetRequiredService<IAuthorizationService>();
        var result = await authorization.AuthorizeAsync(principal, resource: null, policy);
        _allowed = result.Succeeded;
    }

    [Then(@"the decision is (.*)")]
    public void ThenTheDecisionIs(string decision)
    {
        Assert.Equal(decision == "allow", _allowed);
    }

    [When(@"I sign in as (.*) and request my profile")]
    public async Task WhenISignInAndRequestMyProfile(string email)
    {
        await SpecContext.SignInAsync(email);
        TestContextProfile = await (await SpecContext.SendAsync(HttpMethod.Get, "/api/v1/auth/me")).Content.ReadAsStringAsync();
    }

    [Then(@"the profile names (.*) with role (.*)")]
    public void ThenTheProfileNames(string email, string role)
    {
        Assert.Contains($"\"email\":\"{email}\"", TestContextProfile, StringComparison.Ordinal);
        Assert.Contains($"\"role\":\"{role}\"", TestContextProfile, StringComparison.Ordinal);
        Assert.Contains("\"tenantName\":\"Northwind Media\"", TestContextProfile, StringComparison.Ordinal);
    }

    [When(@"I request my profile without signing in")]
    public async Task WhenIRequestMyProfileWithoutSigningIn()
    {
        using var anonymous = SpecContext.Api.CreateClient();
        SpecContext.Response = await anonymous.GetAsync("/api/v1/auth/me");
    }

    [When(@"I send a request with a tampered session cookie")]
    public async Task WhenISendATamperedCookie()
    {
        using var client = SpecContext.Api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Add("Cookie", "adledger_auth=not-a-real-token");
        SpecContext.Response = await client.SendAsync(request);
    }

    [When(@"I sign in without the X-Requested-With header")]
    public async Task WhenISignInWithoutTheHeader()
    {
        using var client = SpecContext.Api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email = "admin@northwind.test", password = SqlServerFixture.SeedPassword }),
        };

        SpecContext.Response = await client.SendAsync(request);
    }

    [When(@"I attempt six wrong-password sign-ins")]
    public async Task WhenIAttemptSixWrongPasswordSignIns()
    {
        // A separate host with the production limit of five per minute, so the
        // other scenarios' sign-ins do not consume this window.
        using var limited = new ApiFactory(SpecContext.Fixture.AppConnection, loginPerMinute: 5, captureLogs: false);
        using var client = limited.CreateClient();

        for (var attempt = 0; attempt < 6; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
            {
                Content = JsonContent.Create(new { email = "admin@northwind.test", password = "wrong-password" }),
            };
            request.Headers.Add(SpecContext.HeaderName, SpecContext.HeaderValue);

            var response = await client.SendAsync(request);
            _loginStatuses.Add(response.StatusCode);
        }
    }

    [Then(@"the first five attempts are rejected with (.*)")]
    public void ThenTheFirstFiveAreRejectedWith(int status)
    {
        Assert.Equal(6, _loginStatuses.Count);
        Assert.All(_loginStatuses.Take(5), actual => Assert.Equal(status, (int)actual));
    }

    [Then(@"the sixth attempt is rejected with (.*)")]
    public void ThenTheSixthIsRejectedWith(int status)
    {
        Assert.Equal(status, (int)_loginStatuses[5]);
    }
}
