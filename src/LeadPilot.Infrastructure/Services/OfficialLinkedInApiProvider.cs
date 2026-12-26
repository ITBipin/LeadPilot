using System.Net.Http.Headers;
using System.Text.Json;
using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;
using Microsoft.Extensions.Logging;

namespace LeadPilot.Infrastructure.Services;

/// <summary>
/// Optional adapter for an official, user-authorized LinkedIn Developer API integration.
/// STRICT COMPLIANCE:
/// - Disabled by default.
/// - Never scrapes LinkedIn HTML, never bypasses login/CAPTCHA/rate limits.
/// - Only queries official api.linkedin.com endpoints using an explicitly supplied OAuth token.
/// </summary>
public class OfficialLinkedInApiProvider : ILinkedInSourceProvider
{
    private readonly ISettingsStore _settingsStore;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<OfficialLinkedInApiProvider> _logger;

    public string ProviderName => "OfficialLinkedInApi";

    public OfficialLinkedInApiProvider(
        ISettingsStore settingsStore,
        IHttpClientFactory httpFactory,
        ILogger<OfficialLinkedInApiProvider> logger)
    {
        _settingsStore = settingsStore;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<RawLinkedInCandidate>> FetchPermittedCandidatesAsync(
        int maxCount,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.GetRuntimeSettingsAsync(cancellationToken);
        if (!settings.LinkedInApiEnabled || string.IsNullOrWhiteSpace(settings.LinkedInApiToken))
        {
            return [];
        }

        // Strict guard: only allow official LinkedIn API host
        if (!Uri.TryCreate(settings.LinkedInApiBaseUrl, UriKind.Absolute, out var baseUri) ||
            !baseUri.Host.Equals("api.linkedin.com", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("LinkedIn API base URL rejected because host is not api.linkedin.com");
            return [];
        }

        try
        {
            // Verify token validity gracefully via permitted endpoint (does not scrape or enumerate profiles).
            var client = _httpFactory.CreateClient("LinkedInApi");
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{settings.LinkedInApiBaseUrl.TrimEnd('/')}/userinfo");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.LinkedInApiToken);
            using var res = await client.SendAsync(req, cancellationToken);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogInformation("Official LinkedIn API token check returned HTTP {StatusCode}; skipping API feed.", (int)res.StatusCode);
                return [];
            }

            // LinkedIn restricts public post discovery APIs strictly to approved partner scopes.
            // Any permitted URN items configured by an approved integration should be pushed to POST /api/intake.
            _ = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Official LinkedIn API call failed safely without fallback scraping.");
            return [];
        }
    }

    public static bool ValidateLinkedInOnlyUrl(string? url) => LinkedInUrlValidator.Validate(url).IsValid;
}
