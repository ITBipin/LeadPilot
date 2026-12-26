using LeadPilot.Application.DTOs;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;

namespace LeadPilot.Application.Interfaces;

public interface ILeadQualificationService
{
    Task<QualificationAnalysisResult> QualifyAndDraftAsync(
        LeadQualificationInput input,
        CancellationToken cancellationToken = default);

    Task<(string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction, string Generator)> RegenerateDraftsAsync(
        Lead lead,
        CancellationToken cancellationToken = default);
}

public interface ILlmClient
{
    AiProviderType ProviderType { get; }
    string ProviderName { get; }

    Task<QualificationAnalysisResult?> TryAnalyzeLeadAsync(
        LeadQualificationInput input,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default);

    Task<(string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction)?> TryRegenerateDraftsAsync(
        Lead lead,
        DeveloperProfileConfig profile,
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string Message)> TestConnectionAsync(
        AiSettingsRuntime settings,
        CancellationToken cancellationToken = default);
}

public sealed record AiSettingsRuntime(
    AiProviderType Provider,
    string Model,
    string BaseUrl,
    string? ApiKey,
    bool LinkedInApiEnabled,
    string? LinkedInApiToken,
    string LinkedInApiBaseUrl,
    int DailyTarget,
    bool SchedulerEnabled,
    int MinimumQualificationScore);

public interface ISettingsStore
{
    Task<AiSettingsRuntime> GetRuntimeSettingsAsync(CancellationToken cancellationToken = default);
    Task<AiSettingsDto> GetPublicSettingsAsync(CancellationToken cancellationToken = default);
    Task<AiSettingsDto> UpdateSettingsAsync(UpdateAiSettingsRequest request, CancellationToken cancellationToken = default);
    Task<DeveloperProfileConfig> GetDeveloperProfileAsync(CancellationToken cancellationToken = default);
}

public interface ILinkedInSourceProvider
{
    string ProviderName { get; }
    Task<IReadOnlyList<RawLinkedInCandidate>> FetchPermittedCandidatesAsync(
        int maxCount,
        CancellationToken cancellationToken = default);
}

public interface ILeadExportService
{
    byte[] ExportToCsv(IReadOnlyList<LeadDto> leads);
    byte[] ExportToExcel(IReadOnlyList<LeadDto> leads);
}

public interface IDiscoveryOrchestrator
{
    Task<DiscoveryRunDto> RunDiscoveryAsync(
        string triggerType,
        string scheduledSlotIst,
        bool forceReprocessPending = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IntakeItemResultDto>> IntakeAsync(
        BulkIntakeRequest request,
        CancellationToken cancellationToken = default);
}

public interface ILeadService
{
    Task<PagedResult<LeadDto>> GetLeadsAsync(LeadFilterRequest filter, CancellationToken cancellationToken = default);
    Task<LeadDto?> GetLeadByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DashboardMetricsDto> GetDashboardMetricsAsync(CancellationToken cancellationToken = default);
    Task<LeadDto?> UpdateStatusAsync(Guid id, UpdateLeadStatusRequest request, CancellationToken cancellationToken = default);
    Task<LeadDto?> UpdateLeadAsync(Guid id, UpdateLeadDraftsRequest request, CancellationToken cancellationToken = default);
    Task<LeadDto?> RegenerateDraftsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> DeleteLeadAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> FlagForRediscoveryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiscoveryQueueItemDto>> GetQueueItemsAsync(QueueItemStatus? status = null, CancellationToken cancellationToken = default);
    Task<bool> DeleteQueueItemAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiscoveryRunDto>> GetRecentRunsAsync(int take = 20, CancellationToken cancellationToken = default);
}
