using Microsoft.AspNetCore.Identity;

namespace AdLedger.Core.Users;

public sealed record AppUser(int UserId, int TenantId, string Email, string PasswordHash, UserRole Role);

public sealed record Tenant(int TenantId, string Name, long DataVersion);

/// <summary>Password hashing with the ASP.NET Core Identity hasher (spec section 5).</summary>
public static class PasswordHashing
{
    private static readonly PasswordHasher<object> Hasher = new();

    public static string Hash(string password) =>
        Hasher.HashPassword(new object(), password);

    public static bool Verify(string passwordHash, string password)
    {
        if (string.IsNullOrEmpty(passwordHash) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        var result = Hasher.VerifyHashedPassword(new object(), passwordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}
