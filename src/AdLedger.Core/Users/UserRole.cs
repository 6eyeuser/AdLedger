namespace AdLedger.Core.Users;

/// <summary>The three roles the API enforces. Stored as text in dbo.AppUser.Role.</summary>
public enum UserRole
{
    Viewer = 0,
    Analyst = 1,
    Admin = 2,
}

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Analyst = "Analyst";
    public const string Viewer = "Viewer";

    public static string ToContract(this UserRole role) => role switch
    {
        UserRole.Admin => Admin,
        UserRole.Analyst => Analyst,
        _ => Viewer,
    };

    public static bool TryParse(string? value, out UserRole role)
    {
        switch (value)
        {
            case Admin:
                role = UserRole.Admin;
                return true;
            case Analyst:
                role = UserRole.Analyst;
                return true;
            case Viewer:
                role = UserRole.Viewer;
                return true;
            default:
                role = UserRole.Viewer;
                return false;
        }
    }
}
