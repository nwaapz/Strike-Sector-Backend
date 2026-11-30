using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StrikeSector.World.Domain.Auth;

namespace StrikeSector.World.Infrastructure.Auth;

public sealed class PlayFabSessionTicketValidator : IPlayFabTokenValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly PlayFabOptions _options;
    private readonly ILogger<PlayFabSessionTicketValidator> _logger;

    public PlayFabSessionTicketValidator(
        HttpClient http,
        IMemoryCache cache,
        IOptions<PlayFabOptions> options,
        ILogger<PlayFabSessionTicketValidator> logger)
    {
        _http = http;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<PlayFabIdentity?> ValidateAsync(string sessionTicket, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sessionTicket))
            return null;

        if (string.IsNullOrWhiteSpace(_options.TitleId) || string.IsNullOrWhiteSpace(_options.SecretKey))
        {
            _logger.LogError("PlayFab TitleId or SecretKey is not configured.");
            return null;
        }

        var cacheKey = "playfab:ticket:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sessionTicket)));
        if (_cache.TryGetValue(cacheKey, out PlayFabIdentity? cached) && cached is not null)
            return cached;

        using var request = new HttpRequestMessage(HttpMethod.Post, "Server/AuthenticateSessionTicket");
        request.Content = JsonContent.Create(new { SessionTicket = sessionTicket });

        using var response = await _http.SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<PlayFabEnvelope>(JsonOptions, cancellationToken);

        if (!response.IsSuccessStatusCode || payload?.Data is null || payload.Data.IsSessionTicketExpired == true)
        {
            _logger.LogWarning(
                "PlayFab ticket rejected: HTTP {Status} error {Error}",
                (int)response.StatusCode,
                payload?.Error ?? payload?.ErrorMessage);
            return null;
        }

        var playFabId = payload.Data.UserInfo?.PlayFabId;
        if (string.IsNullOrWhiteSpace(playFabId))
            return null;

        var displayName = payload.Data.UserInfo?.TitleInfo?.DisplayName;
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = await GetTitleDisplayNameAsync(playFabId, cancellationToken);

        var identity = new PlayFabIdentity(playFabId, displayName);
        var ttl = TimeSpan.FromMinutes(Math.Max(1, _options.TicketCacheMinutes));
        _cache.Set(cacheKey, identity, ttl);
        return identity;
    }

    public async Task<string?> GetTitleDisplayNameAsync(string playFabId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(playFabId) || string.IsNullOrWhiteSpace(_options.SecretKey))
            return null;

        using var request = new HttpRequestMessage(HttpMethod.Post, "Server/GetPlayerProfile");
        request.Content = JsonContent.Create(new
        {
            PlayFabId = playFabId,
            ProfileConstraints = new { ShowDisplayName = true }
        });

        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        var payload = await response.Content.ReadFromJsonAsync<PlayFabProfileEnvelope>(JsonOptions, cancellationToken);
        var name = payload?.Data?.PlayerProfile?.DisplayName;
        return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
    }

    private sealed class PlayFabEnvelope
    {
        public PlayFabAuthData? Data { get; set; }
        public string? Error { get; set; }
        public string? ErrorMessage { get; set; }
    }

    private sealed class PlayFabAuthData
    {
        public bool? IsSessionTicketExpired { get; set; }
        public PlayFabUserInfo? UserInfo { get; set; }
    }

    private sealed class PlayFabUserInfo
    {
        public string? PlayFabId { get; set; }
        public PlayFabTitleInfo? TitleInfo { get; set; }
    }

    private sealed class PlayFabTitleInfo
    {
        public string? DisplayName { get; set; }
    }

    private sealed class PlayFabProfileEnvelope
    {
        public PlayFabProfileData? Data { get; set; }
    }

    private sealed class PlayFabProfileData
    {
        public PlayFabPlayerProfile? PlayerProfile { get; set; }
    }

    private sealed class PlayFabPlayerProfile
    {
        public string? DisplayName { get; set; }
    }
}
