using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;
using Microsoft.Extensions.Logging;

namespace LeadPilot.Infrastructure.Services;

internal static class LlmPromptBuilder
{
    public static string BuildSystemPrompt(DeveloperProfileConfig profile) =>
        $$"""
        You are LeadPilot, an expert freelance client qualification and outreach assistant for a Senior / Lead Full Stack .NET Developer.
        Developer profile:
        - Experience: {{profile.ExperienceYears}} years in IT
        - Role: {{profile.PrimaryRole}}
        - Backend: {{string.Join(", ", profile.BackendSkills)}}
        - Frontend: {{string.Join(", ", profile.FrontendSkills)}}
        - Databases: {{string.Join(", ", profile.DatabaseSkills)}}
        - Cloud: {{string.Join(", ", profile.CloudSkills)}}
        - Architecture: {{string.Join(", ", profile.ArchitectureSkills)}}
        - Availability: {{profile.Availability}}
        - Target Market: {{profile.TargetMarket}} (priority: {{string.Join(", ", profile.PriorityCountries)}})

        STRICT ANTI-HALLUCINATION RULES:
        - NEVER invent names, job titles, companies, countries, URLs, or project requirements not explicitly present in the provided LinkedIn text.
        - When a field is not explicitly present, return "Not verified".
        - Exclude recruiters without direct client-side requirements and posts with no verifiable software development signals.
        - Connection request MUST be natural professional English, short, personalized, NO aggressive sales pitch, and STRICTLY <= 300 characters.
        - Follow-up message must explain how the developer can help, highlight relevant .NET/React/Angular/Azure skills, offer part-time remote freelance collaboration, and be friendly and professional.
        - Return ONLY valid JSON matching the requested schema (no markdown fences).
        """;

    public static string BuildAnalyzeUserPrompt(LeadQualificationInput input, int minScore) =>
        $$"""
        Analyze this LinkedIn-only lead candidate and respond with ONLY a JSON object:
        {
          "isQualified": boolean,
          "rejectionReason": string | null,
          "personName": string,
          "jobTitle": string,
          "companyName": string,
          "country": string,
          "evidence": string,
          "technologyRequirements": string,
          "relevanceScore": int (0-25),
          "requirementsEvidenceScore": int (0-25),
          "collaborationFitScore": int (0-15),
          "companyRelevanceScore": int (0-15),
          "decisionMakerScore": int (0-10),
          "activityRecencyScore": int (0-10),
          "leadScore": int (1-10),
          "scoreExplanation": string,
          "connectionRequestDraft": string (<= 300 chars),
          "followUpMessageDraft": string,
          "recommendedNextAction": string
        }

        Minimum qualification score: {{minScore}}/10.
        Provided fields:
        - LinkedIn Profile URL: {{input.CanonicalProfileUrl}}
        - LinkedIn Company URL: {{input.CanonicalCompanyUrl}}
        - LinkedIn Post URL: {{input.CanonicalPostUrl}}
        - Person Name: {{input.Candidate.PersonName ?? Lead.NotVerified}}
        - Job Title: {{input.Candidate.JobTitle ?? Lead.NotVerified}}
        - Company Name: {{input.Candidate.CompanyName ?? Lead.NotVerified}}
        - Country: {{input.Candidate.Country ?? Lead.NotVerified}}
        - Activity Date (UTC): {{input.Candidate.ActivityDateUtc?.ToString("O") ?? "Not verified"}}
        - Pasted LinkedIn Post / Profile Content:
        """
        + (input.Candidate.RawContent ?? string.Empty);

    public static string BuildRegenerateUserPrompt(Lead lead) =>
        $$"""
        Regenerate fresh, personalized LinkedIn DRAFT messages (never sent automatically) for this verified lead.
        Respond with ONLY a JSON object:
        {
          "connectionRequestDraft": string (<= 300 chars),
          "followUpMessageDraft": string,
          "recommendedNextAction": string
        }

        Lead facts (do not invent anything beyond these):
        - Name: {{lead.PersonName}}
        - Job Title: {{lead.JobTitle}}
        - Company: {{lead.CompanyName}}
        - Country: {{lead.Country}}
        - Tech Requirements: {{lead.TechnologyRequirements}}
        - Evidence: {{lead.Evidence}}
        - Post URL: {{lead.LinkedInPostUrl}}
        - Lead Score: {{lead.LeadScore}}/10
        """;

    public static string ExtractJson(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```"))
        {
            var firstNewline = trimmed.IndexOf('\n');
            if (firstNewline >= 0) trimmed = trimmed[(firstNewline + 1)..];
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) trimmed = trimmed[..lastFence];
        }
        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            return trimmed[start..(end + 1)];
        }
        return trimmed;
    }

    public static QualificationAnalysisResult? ParseAnalysis(string rawText, string generatorUsed)
    {
        try
        {
            var json = ExtractJson(rawText);
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;

            var relevance = Clamp(GetInt(r, "relevanceScore"), 0, 25);
            var req = Clamp(GetInt(r, "requirementsEvidenceScore"), 0, 25);
            var collab = Clamp(GetInt(r, "collaborationFitScore"), 0, 15);
            var comp = Clamp(GetInt(r, "companyRelevanceScore"), 0, 15);
            var dm = Clamp(GetInt(r, "decisionMakerScore"), 0, 10);
            var rec = Clamp(GetInt(r, "activityRecencyScore"), 0, 10);
            var total100 = relevance + req + collab + comp + dm + rec;
            var score = GetInt(r, "leadScore");
            if (score is < 1 or > 10)
                score = total100 == 0 ? 1 : Clamp((int)Math.Round(total100 / 10.0), 1, 10);

            var connDraft = LinkedInUrlValidator.EnforceConnectionRequestLimit(GetStr(r, "connectionRequestDraft") ?? string.Empty);

            return new QualificationAnalysisResult(
                IsQualified: r.TryGetProperty("isQualified", out var q) && q.ValueKind == JsonValueKind.True,
                RejectionReason: GetStr(r, "rejectionReason"),
                PersonName: NotVerifiedIfBlank(GetStr(r, "personName")),
                JobTitle: NotVerifiedIfBlank(GetStr(r, "jobTitle")),
                CompanyName: NotVerifiedIfBlank(GetStr(r, "companyName")),
                Country: NotVerifiedIfBlank(GetStr(r, "country")),
                Evidence: NotVerifiedIfBlank(GetStr(r, "evidence")),
                TechnologyRequirements: NotVerifiedIfBlank(GetStr(r, "technologyRequirements")),
                RelevanceScore: relevance,
                RequirementsEvidenceScore: req,
                CollaborationFitScore: collab,
                CompanyRelevanceScore: comp,
                DecisionMakerScore: dm,
                ActivityRecencyScore: rec,
                LeadScore: score,
                ScoreExplanation: GetStr(r, "scoreExplanation") ?? $"AI Score {score}/10 ({total100}/100).",
                ConnectionRequestDraft: connDraft,
                FollowUpMessageDraft: GetStr(r, "followUpMessageDraft") ?? string.Empty,
                RecommendedNextAction: GetStr(r, "recommendedNextAction") ?? "Review lead on LinkedIn before sending connection request.",
                GeneratorUsed: generatorUsed);
        }
        catch
        {
            return null;
        }
    }

    public static (string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction)? ParseDrafts(string rawText)
    {
        try
        {
            var json = ExtractJson(rawText);
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var conn = LinkedInUrlValidator.EnforceConnectionRequestLimit(GetStr(r, "connectionRequestDraft") ?? string.Empty);
            var follow = GetStr(r, "followUpMessageDraft") ?? string.Empty;
            var next = GetStr(r, "recommendedNextAction") ?? "Review and manually send connection request on LinkedIn.";
            if (string.IsNullOrWhiteSpace(conn) || string.IsNullOrWhiteSpace(follow)) return null;
            return (conn, follow, next);
        }
        catch
        {
            return null;
        }
    }

    private static string? GetStr(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static int GetInt(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var p)) return 0;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var v)) return v;
        if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out var sv)) return sv;
        return 0;
    }

    private static string NotVerifiedIfBlank(string? s) =>
        string.IsNullOrWhiteSpace(s) ? Lead.NotVerified : s.Trim();

    private static int Clamp(int v, int min, int max) => Math.Clamp(v, min, max);
}

public class OpenAiCompatibleLlmClient : ILlmClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<OpenAiCompatibleLlmClient> _logger;
    public AiProviderType ProviderType { get; }
    public string ProviderName => ProviderType.ToString();

    public OpenAiCompatibleLlmClient(
        AiProviderType providerType,
        IHttpClientFactory httpFactory,
        ILogger<OpenAiCompatibleLlmClient> logger)
    {
        ProviderType = providerType;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<QualificationAnalysisResult?> TryAnalyzeLeadAsync(
        LeadQualificationInput input,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var content = await SendChatAsync(
            LlmPromptBuilder.BuildSystemPrompt(profile),
            LlmPromptBuilder.BuildAnalyzeUserPrompt(input, settings.MinimumQualificationScore),
            settings,
            cancellationToken);

        return content is null ? null : LlmPromptBuilder.ParseAnalysis(content, $"{ProviderName}:{settings.Model}");
    }

    public async Task<(string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction)?> TryRegenerateDraftsAsync(
        Lead lead,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var content = await SendChatAsync(
            LlmPromptBuilder.BuildSystemPrompt(profile),
            LlmPromptBuilder.BuildRegenerateUserPrompt(lead),
            settings,
            cancellationToken);

        return content is null ? null : LlmPromptBuilder.ParseDrafts(content);
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var reply = await SendChatAsync("Reply with OK.", "Respond with JSON: {\"status\":\"OK\"}", settings, cancellationToken);
        return reply is not null
            ? (true, $"Connected successfully to {ProviderName} ({settings.Model}).")
            : (false, $"Failed to connect to {ProviderName}. Check Base URL, Model, and API Key.");
    }

    private async Task<string?> SendChatAsync(string systemPrompt, string userPrompt, AiSettingsRuntime settings, CancellationToken ct)
    {
        try
        {
            if (ProviderType != AiProviderType.Ollama && string.IsNullOrWhiteSpace(settings.ApiKey))
                return null;

            var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl)
                ? SettingsStore.GetDefaultBaseUrl(ProviderType)
                : settings.BaseUrl.TrimEnd('/');
            var model = string.IsNullOrWhiteSpace(settings.Model)
                ? SettingsStore.GetDefaultModel(ProviderType)
                : settings.Model;

            var client = _httpFactory.CreateClient("LlmClient");
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions");
            if (!string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
            }

            var payload = new
            {
                model,
                temperature = 0.2,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            };

            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var res = await client.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("{Provider} returned HTTP {StatusCode}", ProviderName, (int)res.StatusCode);
                return null;
            }

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            return doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "{Provider} request failed", ProviderName);
            return null;
        }
    }
}

public class GeminiLlmClient : ILlmClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<GeminiLlmClient> _logger;
    public AiProviderType ProviderType => AiProviderType.Gemini;
    public string ProviderName => "Gemini";

    public GeminiLlmClient(IHttpClientFactory httpFactory, ILogger<GeminiLlmClient> logger)
    {
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<QualificationAnalysisResult?> TryAnalyzeLeadAsync(
        LeadQualificationInput input,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var content = await GenerateAsync(
            LlmPromptBuilder.BuildSystemPrompt(profile),
            LlmPromptBuilder.BuildAnalyzeUserPrompt(input, settings.MinimumQualificationScore),
            settings,
            cancellationToken);

        return content is null ? null : LlmPromptBuilder.ParseAnalysis(content, $"Gemini:{settings.Model}");
    }

    public async Task<(string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction)?> TryRegenerateDraftsAsync(
        Lead lead,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var content = await GenerateAsync(
            LlmPromptBuilder.BuildSystemPrompt(profile),
            LlmPromptBuilder.BuildRegenerateUserPrompt(lead),
            settings,
            cancellationToken);

        return content is null ? null : LlmPromptBuilder.ParseDrafts(content);
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var reply = await GenerateAsync("Reply with OK.", "Respond with JSON: {\"status\":\"OK\"}", settings, cancellationToken);
        return reply is not null
            ? (true, $"Connected successfully to Gemini ({settings.Model}).")
            : (false, "Failed to connect to Gemini. Check Model and API Key.");
    }

    private async Task<string?> GenerateAsync(string systemPrompt, string userPrompt, AiSettingsRuntime settings, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey)) return null;
            var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl)
                ? SettingsStore.GetDefaultBaseUrl(AiProviderType.Gemini)
                : settings.BaseUrl.TrimEnd('/');
            var model = string.IsNullOrWhiteSpace(settings.Model)
                ? SettingsStore.GetDefaultModel(AiProviderType.Gemini)
                : settings.Model;

            var url = $"{baseUrl}/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(settings.ApiKey)}";
            var payload = new
            {
                systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = new[] { new { parts = new[] { new { text = userPrompt } } } },
                generationConfig = new { temperature = 0.2, responseMimeType = "application/json" }
            };

            var client = _httpFactory.CreateClient("LlmClient");
            using var res = await client.PostAsync(url, new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"), ct);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("Gemini returned HTTP {StatusCode}", (int)res.StatusCode);
                return null;
            }

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            return doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gemini request failed");
            return null;
        }
    }
}

public class AnthropicLlmClient : ILlmClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<AnthropicLlmClient> _logger;
    public AiProviderType ProviderType => AiProviderType.Anthropic;
    public string ProviderName => "Anthropic";

    public AnthropicLlmClient(IHttpClientFactory httpFactory, ILogger<AnthropicLlmClient> logger)
    {
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<QualificationAnalysisResult?> TryAnalyzeLeadAsync(
        LeadQualificationInput input,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var content = await SendAsync(
            LlmPromptBuilder.BuildSystemPrompt(profile),
            LlmPromptBuilder.BuildAnalyzeUserPrompt(input, settings.MinimumQualificationScore),
            settings,
            cancellationToken);

        return content is null ? null : LlmPromptBuilder.ParseAnalysis(content, $"Anthropic:{settings.Model}");
    }

    public async Task<(string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction)?> TryRegenerateDraftsAsync(
        Lead lead,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var content = await SendAsync(
            LlmPromptBuilder.BuildSystemPrompt(profile),
            LlmPromptBuilder.BuildRegenerateUserPrompt(lead),
            settings,
            cancellationToken);

        return content is null ? null : LlmPromptBuilder.ParseDrafts(content);
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default)
    {
        var reply = await SendAsync("Reply with OK.", "Respond with JSON: {\"status\":\"OK\"}", settings, cancellationToken);
        return reply is not null
            ? (true, $"Connected successfully to Anthropic ({settings.Model}).")
            : (false, "Failed to connect to Anthropic. Check Model and API Key.");
    }

    private async Task<string?> SendAsync(string systemPrompt, string userPrompt, AiSettingsRuntime settings, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey)) return null;
            var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl)
                ? SettingsStore.GetDefaultBaseUrl(AiProviderType.Anthropic)
                : settings.BaseUrl.TrimEnd('/');
            var model = string.IsNullOrWhiteSpace(settings.Model)
                ? SettingsStore.GetDefaultModel(AiProviderType.Anthropic)
                : settings.Model;

            var client = _httpFactory.CreateClient("LlmClient");
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/messages");
            req.Headers.Add("x-api-key", settings.ApiKey);
            req.Headers.Add("anthropic-version", "2023-06-01");

            var payload = new
            {
                model,
                max_tokens = 1200,
                temperature = 0.2,
                system = systemPrompt,
                messages = new[] { new { role = "user", content = userPrompt } }
            };

            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var res = await client.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("Anthropic returned HTTP {StatusCode}", (int)res.StatusCode);
                return null;
            }

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            return doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Anthropic request failed");
            return null;
        }
    }
}
