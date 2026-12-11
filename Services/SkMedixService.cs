using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MegaSkins.Services;

/// <summary>
/// Resolves SKLauncher / SkMedix profiles by deriving the same offline-player UUID
/// used by CustomSkinLoader's SkmedixAPI implementation.
/// </summary>
public sealed class SkMedixService : ISkinSource
{
    private const string ProfileUrl = "https://sessionserver.skmedix.pl/profile/secure/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SkMedixService> _logger;

    public string Name => "SKLauncher (SkMedix)";

    public SkMedixService(IHttpClientFactory httpClientFactory, ILogger<SkMedixService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<SkinContext?> GetSkinContextAsync(
        string username,
        CancellationToken cancellationToken = default)
    {
        var offlineUuid = GetOfflineUuid(username);
        var client = _httpClientFactory.CreateClient(HttpClients.SkMedix);
        using var response = await client.GetAsync($"{ProfileUrl}{offlineUuid}.json", cancellationToken);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent)
            return null;

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogDebug("SkMedix returned {Status} for {Username}",
                (int)response.StatusCode, username);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        SkMedixProfile? profile;
        try
        {
            profile = JsonSerializer.Deserialize<SkMedixProfile>(json);
        }
        catch (JsonException ex)
        {
            // The service may return an HTML 404 page for a profile that does not exist.
            _logger.LogDebug(ex, "SkMedix returned an unreadable profile for {Username}", username);
            return null;
        }

        var skin = profile?.Textures?.Skin;
        if (!Uri.TryCreate(skin?.Url, UriKind.Absolute, out var skinUri) ||
            (skinUri.Scheme != Uri.UriSchemeHttps && skinUri.Scheme != Uri.UriSchemeHttp))
            return null;

        var textureClient = _httpClientFactory.CreateClient(HttpClients.Textures);
        using var textureResponse = await textureClient.GetAsync(skinUri, cancellationToken);
        if (!textureResponse.IsSuccessStatusCode)
        {
            _logger.LogWarning("SkMedix texture download failed ({Status}) for {Username}: {Url}",
                (int)textureResponse.StatusCode, username, skinUri);
            return null;
        }

        var bytes = await textureResponse.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length == 0)
            return null;

        return new SkinContext(bytes, skin?.Metadata?.Model == "slim");
    }

    /// <summary>
    /// Java UUID.nameUUIDFromBytes("OfflinePlayer:" + username), rendered without dashes.
    /// Java's implementation uses MD5, UUID version 3, and the RFC 4122 variant bits.
    /// </summary>
    internal static string GetOfflineUuid(string username)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes("OfflinePlayer:" + username));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);

        var hex = Convert.ToHexString(hash).ToLowerInvariant();
        return hex;
    }
}

public sealed class SkMedixProfile
{
    [JsonPropertyName("textures")]
    public SkMedixTextures? Textures { get; set; }
}

public sealed class SkMedixTextures
{
    [JsonPropertyName("SKIN")]
    public MojangTexture? Skin { get; set; }
}

