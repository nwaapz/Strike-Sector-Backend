namespace StrikeSector.World.Api.Auth;

public static class AdminAuthenticationDefaults
{
    public const string Scheme = "AdminCookie";
    public const string Policy = "Admin";
}

public sealed class AdminOptions
{
    public const string SectionName = "Admin";
    public string Username { get; set; } = "admin";
    public string Password { get; set; } = string.Empty;
}
