using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AdLedger.Core.Users;
using Microsoft.IdentityModel.Tokens;

namespace AdLedger.Api.Auth;

public sealed class TokenService(byte[] signingKey, string issuer)
{
    public const string CookieName = "adledger_auth";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    public string Create(AppUser user, string tenantName)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(signingKey), SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.UserId.ToString()),
            new Claim("email", user.Email),
            new Claim("role", user.Role.ToContract()),
            new Claim("tenantId", user.TenantId.ToString()),
            new Claim("tenantName", tenantName),
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: issuer,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.Add(Lifetime),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static byte[] KeyFrom(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException("Jwt:SigningKey (or JWT_SIGNING_KEY) is required.");
        }

        var bytes = Encoding.UTF8.GetBytes(configured);
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("The JWT signing key must be at least 32 bytes.");
        }

        return bytes;
    }
}
