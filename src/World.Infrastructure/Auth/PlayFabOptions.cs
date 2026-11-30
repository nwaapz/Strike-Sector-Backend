namespace StrikeSector.World.Infrastructure.Auth;

public sealed class PlayFabOptions
{
    public const string SectionName = "PlayFab";

    public string TitleId { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool AllowDevBypass { get; set; }
    public int TicketCacheMinutes { get; set; } = 5;
}
