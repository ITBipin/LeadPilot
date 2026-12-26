using LeadPilot.Domain.Enums;

namespace LeadPilot.Application.DTOs;

public record LeadDto(
    Guid Id,
    string PersonName,
    string JobTitle,
    string CompanyName,
    string Country,
    string LinkedInProfileUrl,
    string LinkedInCompanyUrl,
    string LinkedInPostUrl,
    string Evidence,
    string TechnologyRequirements,
    int LeadScore,
    string ConnectionRequestDraft,
    int ConnectionRequestLength,
    string FollowUpMessageDraft,
    string RecommendedNextAction,
    LeadScoreBreakdownDto ScoreBreakdown,
    LeadStatus Status,
    string StatusLabel,
    DiscoverySourceType SourceType,
    string DraftGenerator,
    string? SourceSnippet,
    DateTimeOffset? ActivityDateUtc,
    string? Notes,
    Guid? DiscoveryRunId,
    bool IsDuplicateCompany,
    bool IsFlaggedForRediscovery,
    DateTimeOffset DiscoveredAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ApprovedAtUtc,
    DateTimeOffset? LastStatusChangedAtUtc,
    IReadOnlyList<LeadStatusHistoryDto> StatusHistory);

public record LeadScoreBreakdownDto(
    int RelevanceScore,
    int RequirementsEvidenceScore,
    int CollaborationFitScore,
    int CompanyRelevanceScore,
    int DecisionMakerScore,
    int ActivityRecencyScore,
    int TotalOutOf100,
    string Explanation);

public record LeadStatusHistoryDto(
    Guid Id,
    LeadStatus? FromStatus,
    string? FromStatusLabel,
    LeadStatus ToStatus,
    string ToStatusLabel,
    string? Note,
    DateTimeOffset ChangedAtUtc);

public record LeadFilterRequest(
    string? Search = null,
    string? Country = null,
    string? Company = null,
    string? JobTitle = null,
    int? MinScore = null,
    int? MaxScore = null,
    LeadStatus? Status = null,
    bool? OnlyHighQuality = null,
    bool? ExcludeRejected = null,
    string SortBy = "score",
    bool SortDesc = true,
    int Page = 1,
    int PageSize = 50);

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public record DashboardMetricsDto(
    int TotalLeadsDiscovered,
    int HighQualityLeads,
    int PendingConnectionRequests,
    int MessagesDrafted,
    int RepliesReceived,
    int FollowUpsRequired,
    int InterviewOpportunities,
    int ConvertedLeads,
    int RejectedLeads,
    int DuplicateCompaniesCount,
    int TodayQualifiedLeads,
    int DailyTarget,
    int PendingQueueItems,
    string ActiveAiProvider,
    IReadOnlyDictionary<string, int> ByStatus,
    IReadOnlyDictionary<string, int> ByCountry,
    IReadOnlyList<DiscoveryRunDto> RecentRuns,
    DateTimeOffset? NextScheduledRunUtc,
    string NextScheduledSlotIst);

public record IntakeLeadRequest(
    string LinkedInUrl,
    string? PersonName = null,
    string? JobTitle = null,
    string? CompanyName = null,
    string? Country = null,
    string? LinkedInCompanyUrl = null,
    string? LinkedInPostUrl = null,
    string? RawContent = null,
    DateTimeOffset? ActivityDateUtc = null,
    bool ProcessImmediately = true,
    bool AllowRediscovery = false);

public record BulkIntakeRequest(
    IReadOnlyList<IntakeLeadRequest> Items,
    bool ProcessImmediately = true);

public record IntakeItemResultDto(
    string InputUrl,
    bool Accepted,
    bool IsDuplicate,
    bool IsQualified,
    string Status,
    string Message,
    LeadDto? Lead,
    Guid? QueueItemId);

public record UpdateLeadStatusRequest(
    LeadStatus Status,
    string? Note = null);

public record UpdateLeadDraftsRequest(
    string? ConnectionRequestDraft = null,
    string? FollowUpMessageDraft = null,
    string? RecommendedNextAction = null,
    string? Notes = null,
    string? PersonName = null,
    string? JobTitle = null,
    string? CompanyName = null,
    string? Country = null,
    string? LinkedInProfileUrl = null,
    string? LinkedInCompanyUrl = null,
    string? LinkedInPostUrl = null,
    string? Evidence = null,
    string? TechnologyRequirements = null);

public record DiscoveryQueueItemDto(
    Guid Id,
    string LinkedInUrl,
    string CanonicalUrl,
    LinkedInUrlType UrlType,
    string? PersonName,
    string? JobTitle,
    string? CompanyName,
    string? Country,
    string? LinkedInCompanyUrl,
    string? LinkedInPostUrl,
    string? RawContent,
    DateTimeOffset? ActivityDateUtc,
    DiscoverySourceType SourceType,
    QueueItemStatus Status,
    string? OutcomeMessage,
    Guid? ResultingLeadId,
    DateTimeOffset EnqueuedAtUtc,
    DateTimeOffset? ProcessedAtUtc);

public record DiscoveryRunDto(
    Guid Id,
    string TriggerType,
    string ScheduledSlotIst,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DiscoveryRunStatus Status,
    int ItemsInspected,
    int LeadsQualified,
    int DuplicatesSkipped,
    int InvalidOrRejectedSkipped,
    int DailyTarget,
    int DailyTotalAfterRun,
    string Summary,
    string? Notes);

public record AiSettingsDto(
    AiProviderType Provider,
    string Model,
    string BaseUrl,
    bool HasApiKey,
    string MaskedApiKey,
    bool LinkedInApiEnabled,
    bool HasLinkedInApiToken,
    string LinkedInApiBaseUrl,
    int DailyTarget,
    bool SchedulerEnabled,
    string[] ScheduleSlotsIst,
    int MinimumQualificationScore);

public record UpdateAiSettingsRequest(
    AiProviderType Provider,
    string? Model = null,
    string? BaseUrl = null,
    string? ApiKey = null,
    bool ClearApiKey = false,
    bool? LinkedInApiEnabled = null,
    string? LinkedInApiToken = null,
    bool ClearLinkedInApiToken = false,
    string? LinkedInApiBaseUrl = null,
    int? DailyTarget = null,
    bool? SchedulerEnabled = null,
    int? MinimumQualificationScore = null);

public record LinkedInSearchTemplateDto(
    string Id,
    string Title,
    string Category,
    string Description,
    string QueryText,
    string LinkedInSearchUrl,
    string SearchType);

public record QualificationAnalysisResult(
    bool IsQualified,
    string? RejectionReason,
    string PersonName,
    string JobTitle,
    string CompanyName,
    string Country,
    string Evidence,
    string TechnologyRequirements,
    int RelevanceScore,
    int RequirementsEvidenceScore,
    int CollaborationFitScore,
    int CompanyRelevanceScore,
    int DecisionMakerScore,
    int ActivityRecencyScore,
    int LeadScore,
    string ScoreExplanation,
    string ConnectionRequestDraft,
    string FollowUpMessageDraft,
    string RecommendedNextAction,
    string GeneratorUsed);

public record RawLinkedInCandidate(
    string SourceUrl,
    LinkedInUrlType UrlType,
    string? PersonName,
    string? JobTitle,
    string? CompanyName,
    string? Country,
    string? LinkedInProfileUrl,
    string? LinkedInCompanyUrl,
    string? LinkedInPostUrl,
    string? RawContent,
    DateTimeOffset? ActivityDateUtc,
    DiscoverySourceType SourceType);

public record LeadQualificationInput(
    RawLinkedInCandidate Candidate,
    string CanonicalProfileUrl,
    string CanonicalCompanyUrl,
    string CanonicalPostUrl);
