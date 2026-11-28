using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AdLedger.Api.Auth;
using AdLedger.Core.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AdLedger.UnitTests;

public sealed class PasswordHashingTests
{
    [Fact]
    public void HashDoesNotStoreThePassword()
    {
        var hash = PasswordHashing.Hash("AdLedger!2026");

        Assert.DoesNotContain("AdLedger!2026", hash, StringComparison.Ordinal);
        Assert.True(hash.Length > 40);
    }

    [Fact]
    public void VerifyAcceptsTheRightPasswordAndRejectsAnother()
    {
        var hash = PasswordHashing.Hash("AdLedger!2026");

        Assert.True(PasswordHashing.Verify(hash, "AdLedger!2026"));
        Assert.False(PasswordHashing.Verify(hash, "adledger!2026"));
        Assert.False(PasswordHashing.Verify(hash, string.Empty));
    }

    [Fact]
    public void TwoHashesOfTheSamePasswordDiffer()
    {
        Assert.NotEqual(PasswordHashing.Hash("AdLedger!2026"), PasswordHashing.Hash("AdLedger!2026"));
    }
}

public sealed class UserRoleTests
{
    [Theory]
    [InlineData("Admin", UserRole.Admin)]
    [InlineData("Analyst", UserRole.Analyst)]
    [InlineData("Viewer", UserRole.Viewer)]
    public void ParsesTheStoredRole(string stored, UserRole expected)
    {
        Assert.True(UserRoles.TryParse(stored, out var role));
        Assert.Equal(expected, role);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("")]
    [InlineData(null)]
    public void RejectsAnythingElse(string? stored)
    {
        Assert.False(UserRoles.TryParse(stored, out _));
    }

    [Fact]
    public void MapsBackToTheContractNames()
    {
        Assert.Equal("Admin", UserRole.Admin.ToContract());
        Assert.Equal("Analyst", UserRole.Analyst.ToContract());
        Assert.Equal("Viewer", UserRole.Viewer.ToContract());
    }
}

public sealed class TokenServiceTests
{
    [Fact]
    public void RejectsAKeyShorterThanThirtyTwoBytes()
    {
        Assert.Throws<InvalidOperationException>(() => TokenService.KeyFrom("short"));
        Assert.Throws<InvalidOperationException>(() => TokenService.KeyFrom(null));
    }

    [Fact]
    public void TokenCarriesTheTenantAndRoleClaimsTheApiReads()
    {
        var key = TokenService.KeyFrom("unit-test-signing-key-0123456789-abcdefgh");
        var service = new TokenService(key, "adledger");
        var user = new AppUser(7, 2, "admin@bluepeak.test", "hash", UserRole.Admin);

        var token = service.Create(user, "Bluepeak Agency");
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal("adledger", parsed.Issuer);
        Assert.Equal("admin@bluepeak.test", parsed.Claims.Single(c => c.Type == "email").Value);
        Assert.Equal("Admin", parsed.Claims.Single(c => c.Type == "role").Value);
        Assert.Equal("2", parsed.Claims.Single(c => c.Type == "tenantId").Value);
        Assert.Equal("Bluepeak Agency", parsed.Claims.Single(c => c.Type == "tenantName").Value);
        Assert.Equal(TimeSpan.FromHours(8).TotalMinutes, (parsed.ValidTo - parsed.ValidFrom).TotalMinutes, 1);
    }
}

public sealed class RolePolicyTests
{
    private static async Task<bool> AllowsAsync(string policy, string role)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(options => options.AddRolePolicies());
        await using var provider = services.BuildServiceProvider();

        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("email", "someone@northwind.test"), new Claim("role", role)],
            authenticationType: "UnitTests",
            nameType: "email",
            roleType: "role"));

        return (await authorization.AuthorizeAsync(principal, null, policy)).Succeeded;
    }

    [Fact]
    public async Task SyncIsAdminOnly()
    {
        Assert.True(await AllowsAsync(RolePolicies.CanSync, "Admin"));
        Assert.False(await AllowsAsync(RolePolicies.CanSync, "Analyst"));
        Assert.False(await AllowsAsync(RolePolicies.CanSync, "Viewer"));
    }

    [Fact]
    public async Task ExportAndAssistantAreClosedToViewers()
    {
        Assert.True(await AllowsAsync(RolePolicies.CanExport, "Analyst"));
        Assert.True(await AllowsAsync(RolePolicies.CanAssistant, "Analyst"));
        Assert.False(await AllowsAsync(RolePolicies.CanExport, "Viewer"));
        Assert.False(await AllowsAsync(RolePolicies.CanAssistant, "Viewer"));
    }
}
