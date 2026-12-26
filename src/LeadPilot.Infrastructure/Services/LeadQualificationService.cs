using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;

namespace LeadPilot.Infrastructure.Services;

public class LeadQualificationService : ILeadQualificationService
{
    private readonly ISettingsStore _settingsStore;
    private readonly IEnumerable<ILlmClient> _llmClients;

    public LeadQualificationService(ISettingsStore settingsStore, IEnumerable<ILlmClient> llmClients)
    {
        _settingsStore = settingsStore;
        _llmClients = llmClients;
    }

    public async Task<QualificationAnalysisResult> QualifyAndDraftAsync(
        LeadQualificationInput input,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.GetRuntimeSettingsAsync(cancellationToken);
        var profile = await _settingsStore.GetDeveloperProfileAsync(cancellationToken);

        // Always compute deterministic baseline for safety & anti-hallucination verification
        var heuristic = LocalHeuristicLeadAnalyzer.Analyze(input, settings.MinimumQualificationScore);

        if (settings.Provider != AiProviderType.LocalHeuristic)
        {
            var client = _llmClients.FirstOrDefault(c => c.ProviderType == settings.Provider);
            if (client is not null)
            {
                var aiResult = await client.TryAnalyzeLeadAsync(input, profile, settings, cancellationToken);
                if (aiResult is not null)
                {
                    // Guardrail: never let AI overwrite user-verified fields with fabricated blanks
                    // and strictly enforce 300-char connection request limit.
                    return aiResult with
                    {
                        PersonName = PickVerified(input.Candidate.PersonName, aiResult.PersonName, heuristic.PersonName),
                        JobTitle = PickVerified(input.Candidate.JobTitle, aiResult.JobTitle, heuristic.JobTitle),
                        CompanyName = PickVerified(input.Candidate.CompanyName, aiResult.CompanyName, heuristic.CompanyName),
                        Country = PickVerified(input.Candidate.Country, aiResult.Country, heuristic.Country),
                        ConnectionRequestDraft = LinkedInUrlValidator.EnforceConnectionRequestLimit(
                            string.IsNullOrWhiteSpace(aiResult.ConnectionRequestDraft)
                                ? heuristic.ConnectionRequestDraft
                                : aiResult.ConnectionRequestDraft),
                        FollowUpMessageDraft = string.IsNullOrWhiteSpace(aiResult.FollowUpMessageDraft)
                            ? heuristic.FollowUpMessageDraft
                            : aiResult.FollowUpMessageDraft
                    };
                }
            }
        }

        return heuristic;
    }

    public async Task<(string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction, string Generator)> RegenerateDraftsAsync(
        Lead lead,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.GetRuntimeSettingsAsync(cancellationToken);
        var profile = await _settingsStore.GetDeveloperProfileAsync(cancellationToken);

        if (settings.Provider != AiProviderType.LocalHeuristic)
        {
            var client = _llmClients.FirstOrDefault(c => c.ProviderType == settings.Provider);
            if (client is not null)
            {
                var aiDrafts = await client.TryRegenerateDraftsAsync(lead, profile, settings, cancellationToken);
                if (aiDrafts.HasValue)
                {
                    return (
                        LinkedInUrlValidator.EnforceConnectionRequestLimit(aiDrafts.Value.ConnectionRequest),
                        aiDrafts.Value.FollowUpMessage,
                        aiDrafts.Value.RecommendedNextAction,
                        $"{client.ProviderName}:{settings.Model}");
                }
            }
        }

        var techList = lead.TechnologyRequirements == Lead.NotVerified
            ? Array.Empty<string>()
            : lead.TechnologyRequirements.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var (conn, follow, next) = LocalHeuristicLeadAnalyzer.BuildDrafts(
            lead.PersonName,
            lead.JobTitle,
            lead.CompanyName,
            techList,
            lead.CollaborationFitScore >= 10,
            false,
            lead.LeadScore,
            lead.LinkedInPostUrl);

        return (conn, follow, next, "LocalHeuristic");
    }

    private static string PickVerified(string? userSupplied, string aiValue, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(userSupplied)) return userSupplied.Trim();
        if (!string.IsNullOrWhiteSpace(aiValue) && !aiValue.Equals(Lead.NotVerified, StringComparison.OrdinalIgnoreCase))
            return aiValue.Trim();
        return fallback;
    }
}
