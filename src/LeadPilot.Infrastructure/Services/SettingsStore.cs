using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;
using LeadPilot.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LeadPilot.Infrastructure.Services;

public class SettingsStore : ISettingsStore
{
    private const string ProtectorPurpose = "LeadPilot.Secrets.v1";

    private const string KeyProvider = "ai.provider";
    private const string KeyModel = "ai.model";
    private const string KeyBaseUrl = "ai.baseUrl";
    private const string KeyApiKey = "ai.apiKey";
    private const string KeyLinkedInApiEnabled = "linkedin.api.enabled";
    private const string KeyLinkedInApiToken = "linkedin.api.token";
    private const string KeyLinkedInApiBaseUrl = "linkedin.api.baseUrl";
    private const string KeyDailyTarget = "discovery.dailyTarget";
    private const string KeySchedulerEnabled = "discovery.schedulerEnabled";
    private const string KeyMinScore = "discovery.minQualificationScore";

    private readonly LeadPilotDbContext _db;
    private readonly IDataProtector _protector;
    private readonly IConfiguration _config;

    public SettingsStore(
        LeadPilotDbContext db,
        IDataProtectionProvider dataProtectionProvider,
        IConfiguration config)
    {
        _db = db;
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        _config = config;
    }

    public async Task<AiSettingsRuntime> GetRuntimeSettingsAsync(CancellationToken cancellationToken = default)
    {
        var map = await _db.AppSettings.AsNoTracking()
            .ToDictionaryAsync(x => x.Key, x => x, cancellationToken);

        var providerStr = GetVal(map, KeyProvider) ?? _config["LeadPilot:Ai:Provider"] ?? nameof(AiProviderType.LocalHeuristic);
        var provider = Enum.TryParse<AiProviderType>(providerStr, true, out var parsed)
            ? parsed
            : AiProviderType.LocalHeuristic;

        var model = GetVal(map, KeyModel) ?? _config["LeadPilot:Ai:Model"] ?? GetDefaultModel(provider);
        var baseUrl = GetVal(map, KeyBaseUrl) ?? _config["LeadPilot:Ai:BaseUrl"] ?? GetDefaultBaseUrl(provider);
        var apiKey = Unprotect(map.GetValueOrDefault(KeyApiKey)) ?? _config["LeadPilot:Ai:ApiKey"];

        var linkedInEnabledStr = GetVal(map, KeyLinkedInApiEnabled) ?? _config["LeadPilot:LinkedInApi:Enabled"] ?? "false";
        var linkedInEnabled = bool.TryParse(linkedInEnabledStr, out var lie) && lie;
        var linkedInToken = Unprotect(map.GetValueOrDefault(KeyLinkedInApiToken)) ?? _config["LeadPilot:LinkedInApi:AccessToken"];
        var linkedInBaseUrl = GetVal(map, KeyLinkedInApiBaseUrl) ?? _config["LeadPilot:LinkedInApi:BaseUrl"] ?? "https://api.linkedin.com/v2";

        var dailyTarget = int.TryParse(GetVal(map, KeyDailyTarget), out var dt) ? Math.Clamp(dt, 1, 50) : 10;
        var schedulerEnabled = !bool.TryParse(GetVal(map, KeySchedulerEnabled), out var se) || se;
        var minScore = int.TryParse(GetVal(map, KeyMinScore), out var ms) ? Math.Clamp(ms, 1, 10) : 4;

        return new AiSettingsRuntime(
            provider,
            model,
            baseUrl,
            string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim(),
            linkedInEnabled,
            string.IsNullOrWhiteSpace(linkedInToken) ? null : linkedInToken.Trim(),
            linkedInBaseUrl,
            dailyTarget,
            schedulerEnabled,
            minScore);
    }

    public async Task<AiSettingsDto> GetPublicSettingsAsync(CancellationToken cancellationToken = default)
    {
        var r = await GetRuntimeSettingsAsync(cancellationToken);
        return new AiSettingsDto(
            Provider: r.Provider,
            Model: r.Model,
            BaseUrl: r.BaseUrl,
            HasApiKey: !string.IsNullOrWhiteSpace(r.ApiKey),
            MaskedApiKey: MaskSecret(r.ApiKey),
            LinkedInApiEnabled: r.LinkedInApiEnabled,
            HasLinkedInApiToken: !string.IsNullOrWhiteSpace(r.LinkedInApiToken),
            LinkedInApiBaseUrl: r.LinkedInApiBaseUrl,
            DailyTarget: r.DailyTarget,
            SchedulerEnabled: r.SchedulerEnabled,
            ScheduleSlotsIst: IstScheduleHelper.DailySlots.Select(s => s.Label).ToArray(),
            MinimumQualificationScore: r.MinimumQualificationScore);
    }

    public async Task<AiSettingsDto> UpdateSettingsAsync(UpdateAiSettingsRequest request, CancellationToken cancellationToken = default)
    {
        await UpsertAsync(KeyProvider, request.Provider.ToString(), false, cancellationToken);

        var model = string.IsNullOrWhiteSpace(request.Model) ? GetDefaultModel(request.Provider) : request.Model.Trim();
        await UpsertAsync(KeyModel, model, false, cancellationToken);

        var baseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? GetDefaultBaseUrl(request.Provider) : request.BaseUrl.Trim();
        await UpsertAsync(KeyBaseUrl, baseUrl, false, cancellationToken);

        if (request.ClearApiKey)
        {
            await RemoveAsync(KeyApiKey, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            await UpsertAsync(KeyApiKey, _protector.Protect(request.ApiKey.Trim()), true, cancellationToken);
        }

        if (request.LinkedInApiEnabled.HasValue)
        {
            await UpsertAsync(KeyLinkedInApiEnabled, request.LinkedInApiEnabled.Value.ToString(), false, cancellationToken);
        }

        if (request.ClearLinkedInApiToken)
        {
            await RemoveAsync(KeyLinkedInApiToken, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(request.LinkedInApiToken))
        {
            await UpsertAsync(KeyLinkedInApiToken, _protector.Protect(request.LinkedInApiToken.Trim()), true, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(request.LinkedInApiBaseUrl))
        {
            await UpsertAsync(KeyLinkedInApiBaseUrl, request.LinkedInApiBaseUrl.Trim(), false, cancellationToken);
        }

        if (request.DailyTarget.HasValue)
        {
            await UpsertAsync(KeyDailyTarget, Math.Clamp(request.DailyTarget.Value, 1, 50).ToString(), false, cancellationToken);
        }

        if (request.SchedulerEnabled.HasValue)
        {
            await UpsertAsync(KeySchedulerEnabled, request.SchedulerEnabled.Value.ToString(), false, cancellationToken);
        }

        if (request.MinimumQualificationScore.HasValue)
        {
            await UpsertAsync(KeyMinScore, Math.Clamp(request.MinimumQualificationScore.Value, 1, 10).ToString(), false, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetPublicSettingsAsync(cancellationToken);
    }

    public Task<DeveloperProfileConfig> GetDeveloperProfileAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new DeveloperProfileConfig());

    private async Task UpsertAsync(string key, string value, bool isEncrypted, CancellationToken ct)
    {
        var existing = await _db.AppSettings.FindAsync([key], ct);
        if (existing is null)
        {
            _db.AppSettings.Add(new AppSetting
            {
                Key = key,
                Value = value,
                IsEncrypted = isEncrypted,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
        }
        else
        {
            existing.Value = value;
            existing.IsEncrypted = isEncrypted;
            existing.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
    }

    private async Task RemoveAsync(string key, CancellationToken ct)
    {
        var existing = await _db.AppSettings.FindAsync([key], ct);
        if (existing is not null)
        {
            _db.AppSettings.Remove(existing);
        }
    }

    private string? GetVal(Dictionary<string, AppSetting> map, string key) =>
        map.TryGetValue(key, out var s) && !string.IsNullOrWhiteSpace(s.Value) ? s.Value : null;

    private string? Unprotect(AppSetting? setting)
    {
        if (setting is null || string.IsNullOrWhiteSpace(setting.Value)) return null;
        if (!setting.IsEncrypted) return setting.Value;
        try
        {
            return _protector.Unprotect(setting.Value);
        }
        catch
        {
            // Key rotated or corrupted; treat as unset rather than crashing startup
            return null;
        }
    }

    private static string MaskSecret(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) return string.Empty;
        if (secret.Length <= 8) return "••••••••";
        return $"{secret[..4]}••••••{secret[^4..]}";
    }

    public static string GetDefaultModel(AiProviderType provider) => provider switch
    {
        AiProviderType.OpenAI => "gpt-4o-mini",
        AiProviderType.Gemini => "gemini-2.0-flash",
        AiProviderType.Anthropic => "claude-3-5-sonnet-latest",
        AiProviderType.Ollama => "llama3.1",
        _ => "local-heuristic-v1"
    };

    public static string GetDefaultBaseUrl(AiProviderType provider) => provider switch
    {
        AiProviderType.OpenAI => "https://api.openai.com/v1",
        AiProviderType.Gemini => "https://generativelanguage.googleapis.com/v1beta",
        AiProviderType.Anthropic => "https://api.anthropic.com/v1",
        AiProviderType.Ollama => "http://localhost:11434/v1",
        _ => string.Empty
    };
}
