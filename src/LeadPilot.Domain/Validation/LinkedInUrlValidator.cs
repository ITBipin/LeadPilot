using System.Text.RegularExpressions;
using LeadPilot.Domain.Enums;

namespace LeadPilot.Domain.Validation;

public sealed record LinkedInUrlValidationResult(
    bool IsValid,
    LinkedInUrlType UrlType,
    string CanonicalUrl,
    string? CanonicalKey,
    string? ErrorMessage);

public static partial class LinkedInUrlValidator
{
    private static readonly HashSet<string> AllowedExactHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "linkedin.com",
        "www.linkedin.com",
        "m.linkedin.com",
        "in.linkedin.com",
        "uk.linkedin.com",
        "ca.linkedin.com",
        "au.linkedin.com",
        "de.linkedin.com",
        "fr.linkedin.com",
        "nl.linkedin.com",
        "sg.linkedin.com",
        "ae.linkedin.com"
    };

    private static readonly string[] BlockedNonLinkedInDomains =
    [
        "upwork.com", "fiverr.com", "freelancer.com", "indeed.com", "naukri.com",
        "glassdoor.com", "wellfound.com", "angel.co", "google.com", "bing.com",
        "toptal.com", "guru.com", "peopleperhour.com", "monster.com", "ziprecruiter.com",
        "github.com", "stackoverflow.com", "x.com", "twitter.com", "reddit.com"
    ];

    // Country subdomains like "se.linkedin.com", "br.linkedin.com" (exactly 2 ASCII letters + .linkedin.com)
    [GeneratedRegex(@"^[a-z]{2}\.linkedin\.com$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CountrySubdomainRegex();

    // /in/<slug>
    [GeneratedRegex(@"^/in/(?<slug>[a-zA-Z0-9\-%._~]+)(?:/.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProfilePathRegex();

    // /company/<slug> or /school/<slug>
    [GeneratedRegex(@"^/company/(?<slug>[a-zA-Z0-9\-%._~]+)(?:/.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CompanyPathRegex();

    // /posts/<slug> or /feed/update/urn:li:...
    [GeneratedRegex(@"^/(?:posts/(?<slug>[^/?#]+)|feed/update/(?<urn>urn:li:[a-zA-Z0-9:_-]+)|pulse/(?<pulse>[^/?#]+))(?:/.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PostPathRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public static LinkedInUrlValidationResult Validate(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return new LinkedInUrlValidationResult(
                false, LinkedInUrlType.Invalid, string.Empty, null,
                "A LinkedIn URL is required. Only publicly accessible linkedin.com profile, company, or post URLs are allowed.");
        }

        var trimmed = rawUrl.Trim();
        if (!trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            // Only auto-prefix https:// if it starts with linkedin.com / www.linkedin.com / xx.linkedin.com
            if (trimmed.StartsWith("linkedin.com/", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("www.linkedin.com/", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(trimmed, @"^[a-z]{2}\.linkedin\.com/", RegexOptions.IgnoreCase))
            {
                trimmed = "https://" + trimmed;
            }
            else
            {
                return new LinkedInUrlValidationResult(
                    false, LinkedInUrlType.Invalid, string.Empty, null,
                    "Only valid https://www.linkedin.com URLs are accepted. External domains are strictly forbidden.");
            }
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return new LinkedInUrlValidationResult(
                false, LinkedInUrlType.Invalid, string.Empty, null,
                "Invalid URL format.");
        }

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        {
            return new LinkedInUrlValidationResult(
                false, LinkedInUrlType.Invalid, string.Empty, null,
                "Only HTTP/HTTPS LinkedIn URLs are allowed.");
        }

        var host = uri.Host.ToLowerInvariant();

        // Explicit check for blocked platforms to provide crystal-clear user feedback
        foreach (var blocked in BlockedNonLinkedInDomains)
        {
            if (host == blocked || host.EndsWith("." + blocked, StringComparison.OrdinalIgnoreCase))
            {
                return new LinkedInUrlValidationResult(
                    false, LinkedInUrlType.Invalid, string.Empty, null,
                    $"Source '{host}' is strictly rejected. LeadPilot operates on LinkedIn-only sources (linkedin.com profiles, company pages, and posts).");
            }
        }

        if (!AllowedExactHosts.Contains(host) && !CountrySubdomainRegex().IsMatch(host))
        {
            return new LinkedInUrlValidationResult(
                false, LinkedInUrlType.Invalid, string.Empty, null,
                $"Host '{host}' is not a valid LinkedIn domain. Only linkedin.com URLs are permitted.");
        }

        var path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return new LinkedInUrlValidationResult(
                false, LinkedInUrlType.Invalid, string.Empty, null,
                "LinkedIn homepage URL is not specific enough. Provide a /in/, /company/, or /posts/ URL.");
        }

        var profileMatch = ProfilePathRegex().Match(path);
        if (profileMatch.Success)
        {
            var slug = profileMatch.Groups["slug"].Value.ToLowerInvariant().Trim('/');
            if (string.IsNullOrWhiteSpace(slug))
            {
                return InvalidPath();
            }

            var canonical = $"https://www.linkedin.com/in/{slug}";
            return new LinkedInUrlValidationResult(true, LinkedInUrlType.Profile, canonical, $"profile:{slug}", null);
        }

        var companyMatch = CompanyPathRegex().Match(path);
        if (companyMatch.Success)
        {
            var slug = companyMatch.Groups["slug"].Value.ToLowerInvariant().Trim('/');
            if (string.IsNullOrWhiteSpace(slug))
            {
                return InvalidPath();
            }

            var canonical = $"https://www.linkedin.com/company/{slug}";
            return new LinkedInUrlValidationResult(true, LinkedInUrlType.Company, canonical, $"company:{slug}", null);
        }

        var postMatch = PostPathRegex().Match(path);
        if (postMatch.Success)
        {
            if (postMatch.Groups["slug"].Success)
            {
                var slug = postMatch.Groups["slug"].Value.Trim('/');
                var canonical = $"https://www.linkedin.com/posts/{slug}";
                return new LinkedInUrlValidationResult(true, LinkedInUrlType.Post, canonical, $"post:{slug.ToLowerInvariant()}", null);
            }

            if (postMatch.Groups["urn"].Success)
            {
                var urn = postMatch.Groups["urn"].Value.Trim('/');
                var canonical = $"https://www.linkedin.com/feed/update/{urn}";
                return new LinkedInUrlValidationResult(true, LinkedInUrlType.Post, canonical, $"post:{urn.ToLowerInvariant()}", null);
            }

            if (postMatch.Groups["pulse"].Success)
            {
                var pulse = postMatch.Groups["pulse"].Value.Trim('/');
                var canonical = $"https://www.linkedin.com/pulse/{pulse}";
                return new LinkedInUrlValidationResult(true, LinkedInUrlType.Post, canonical, $"pulse:{pulse.ToLowerInvariant()}", null);
            }
        }

        // Reject login/jobs/search/redirect wrapper pages
        if (path.StartsWith("/redir/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/safety/", StringComparison.OrdinalIgnoreCase))
        {
            return new LinkedInUrlValidationResult(
                false, LinkedInUrlType.Invalid, string.Empty, null,
                "LinkedIn redirect URLs are not allowed. Paste the direct /in/, /company/, or /posts/ URL.");
        }

        return InvalidPath();
    }

    public static string NormalizeCompanyName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            name.Equals(Entities.Lead.NotVerified, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var normalized = WhitespaceRegex().Replace(name.Trim().ToLowerInvariant(), " ");
        // Strip common legal suffixes for duplicate company detection
        string[] suffixes = [" pvt ltd", " pvt. ltd.", " private limited", " ltd.", " ltd", " llc", " inc.", " inc", " corp.", " corp", " gmbh", " limited", " technologies", " technology", " solutions", " software", " llp"];
        foreach (var suffix in suffixes)
        {
            if (normalized.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && normalized.Length > suffix.Length + 2)
            {
                normalized = normalized[..^suffix.Length].Trim();
                break;
            }
        }

        return Regex.Replace(normalized, @"[^a-z0-9]", "");
    }

    public static string EnforceConnectionRequestLimit(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return string.Empty;
        var clean = WhitespaceRegex().Replace(message.Trim(), " ");
        if (clean.Length <= Entities.Lead.MaxConnectionRequestLength) return clean;

        // Trim cleanly at word boundary within 300 characters
        var maxIdx = Entities.Lead.MaxConnectionRequestLength - 1;
        var cut = clean.LastIndexOf(' ', maxIdx);
        if (cut < 120) cut = maxIdx;
        return clean[..cut].TrimEnd(',', ';', '-', ' ') + "…";
    }

    private static LinkedInUrlValidationResult InvalidPath() =>
        new(false, LinkedInUrlType.Invalid, string.Empty, null,
            "Only LinkedIn profile (/in/...), company (/company/...), or post (/posts/..., /feed/update/..., /pulse/...) URLs are accepted.");
}
