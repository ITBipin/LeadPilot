using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;
using LeadPilot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LeadPilot.Infrastructure.Services;

public class LeadService : ILeadService
{
    private readonly LeadPilotDbContext _db;
    private readonly ILeadQualificationService _qualificationService;
    private readonly ISettingsStore _settingsStore;

    public LeadService(
        LeadPilotDbContext db,
        ILeadQualificationService qualificationService,
        ISettingsStore settingsStore)
    {
        _db = db;
        _qualificationService = qualificationService;
        _settingsStore = settingsStore;
    }

    public async Task<PagedResult<LeadDto>> GetLeadsAsync(LeadFilterRequest filter, CancellationToken cancellationToken = default)
    {
        var query = _db.Leads
            .AsNoTracking()
            .Include(l => l.StatusHistory)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(l =>
                l.PersonName.ToLower().Contains(term) ||
                l.CompanyName.ToLower().Contains(term) ||
                l.JobTitle.ToLower().Contains(term) ||
                l.Country.ToLower().Contains(term) ||
                l.TechnologyRequirements.ToLower().Contains(term) ||
                l.Evidence.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(filter.Country))
        {
            var c = filter.Country.Trim().ToLowerInvariant();
            query = query.Where(l => l.Country.ToLower().Contains(c));
        }

        if (!string.IsNullOrWhiteSpace(filter.Company))
        {
            var comp = filter.Company.Trim().ToLowerInvariant();
            query = query.Where(l => l.CompanyName.ToLower().Contains(comp));
        }

        if (!string.IsNullOrWhiteSpace(filter.JobTitle))
        {
            var jt = filter.JobTitle.Trim().ToLowerInvariant();
            query = query.Where(l => l.JobTitle.ToLower().Contains(jt));
        }

        if (filter.MinScore.HasValue)
            query = query.Where(l => l.LeadScore >= filter.MinScore.Value);

        if (filter.MaxScore.HasValue)
            query = query.Where(l => l.LeadScore <= filter.MaxScore.Value);

        if (filter.Status.HasValue)
            query = query.Where(l => l.Status == filter.Status.Value);

        if (filter.OnlyHighQuality == true)
            query = query.Where(l => l.LeadScore >= 7);

        if (filter.ExcludeRejected == true)
            query = query.Where(l => l.Status != LeadStatus.Rejected);

        var total = await query.CountAsync(cancellationToken);

        query = (filter.SortBy?.ToLowerInvariant(), filter.SortDesc) switch
        {
            ("name", true) => query.OrderByDescending(l => l.PersonName),
            ("name", false) => query.OrderBy(l => l.PersonName),
            ("company", true) => query.OrderByDescending(l => l.CompanyName),
            ("company", false) => query.OrderBy(l => l.CompanyName),
            ("date", true) => query.OrderByDescending(l => l.DiscoveredAtUtc),
            ("date", false) => query.OrderBy(l => l.DiscoveredAtUtc),
            ("status", true) => query.OrderByDescending(l => l.Status),
            ("status", false) => query.OrderBy(l => l.Status),
            (_, false) => query.OrderBy(l => l.LeadScore).ThenByDescending(l => l.DiscoveredAtUtc),
            _ => query.OrderByDescending(l => l.LeadScore).ThenByDescending(l => l.DiscoveredAtUtc)
        };

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 500);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<LeadDto>(items.Select(l => l.ToDto()).ToList(), total, page, pageSize);
    }

    public async Task<LeadDto?> GetLeadByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads
            .AsNoTracking()
            .Include(l => l.StatusHistory)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

        return lead?.ToDto();
    }

    public async Task<DashboardMetricsDto> GetDashboardMetricsAsync(CancellationToken cancellationToken = default)
    {
        var allLeads = await _db.Leads.AsNoTracking().ToListAsync(cancellationToken);
        var settings = await _settingsStore.GetRuntimeSettingsAsync(cancellationToken);
        var (dayStart, dayEnd) = IstScheduleHelper.GetTodayIstBoundsUtc(DateTimeOffset.UtcNow);
        var (nextRunUtc, nextSlotLabel) = IstScheduleHelper.GetNextSlot(DateTimeOffset.UtcNow);

        var byStatus = Enum.GetValues<LeadStatus>()
            .ToDictionary(s => s.ToDisplayLabel(), s => allLeads.Count(l => l.Status == s));

        var byCountry = allLeads
            .GroupBy(l => string.IsNullOrWhiteSpace(l.Country) ? Lead.NotVerified : l.Country)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .ToDictionary(g => g.Key, g => g.Count());

        var recentRuns = await _db.DiscoveryRuns
            .AsNoTracking()
            .OrderByDescending(r => r.StartedAtUtc)
            .Take(8)
            .ToListAsync(cancellationToken);

        var pendingQueue = await _db.DiscoveryQueueItems.CountAsync(q => q.Status == QueueItemStatus.Pending, cancellationToken);

        return new DashboardMetricsDto(
            TotalLeadsDiscovered: allLeads.Count,
            HighQualityLeads: allLeads.Count(l => l.LeadScore >= 7 && l.Status != LeadStatus.Rejected),
            PendingConnectionRequests: allLeads.Count(l => l.Status is LeadStatus.NewLead or LeadStatus.Approved),
            MessagesDrafted: allLeads.Count(l => !string.IsNullOrWhiteSpace(l.ConnectionRequestDraft) || !string.IsNullOrWhiteSpace(l.FollowUpMessageDraft)),
            RepliesReceived: allLeads.Count(l => l.Status is LeadStatus.Replied or LeadStatus.Interested or LeadStatus.MeetingScheduled or LeadStatus.Converted),
            FollowUpsRequired: allLeads.Count(l => l.Status == LeadStatus.FollowUpRequired),
            InterviewOpportunities: allLeads.Count(l => l.Status is LeadStatus.Interested or LeadStatus.MeetingScheduled),
            ConvertedLeads: allLeads.Count(l => l.Status == LeadStatus.Converted),
            RejectedLeads: allLeads.Count(l => l.Status == LeadStatus.Rejected),
            DuplicateCompaniesCount: allLeads.Count(l => l.IsDuplicateCompany),
            TodayQualifiedLeads: allLeads.Count(l => l.DiscoveredAtUtc >= dayStart && l.DiscoveredAtUtc < dayEnd),
            DailyTarget: settings.DailyTarget,
            PendingQueueItems: pendingQueue,
            ActiveAiProvider: settings.Provider.ToString(),
            ByStatus: byStatus,
            ByCountry: byCountry,
            RecentRuns: recentRuns.Select(r => r.ToDto()).ToList(),
            NextScheduledRunUtc: settings.SchedulerEnabled ? nextRunUtc : null,
            NextScheduledSlotIst: settings.SchedulerEnabled ? nextSlotLabel : "Paused");
    }

    public async Task<LeadDto?> UpdateStatusAsync(Guid id, UpdateLeadStatusRequest request, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads
            .Include(l => l.StatusHistory)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

        if (lead is null) return null;

        var oldStatus = lead.Status;
        lead.Status = request.Status;
        lead.UpdatedAtUtc = DateTimeOffset.UtcNow;
        lead.LastStatusChangedAtUtc = DateTimeOffset.UtcNow;
        if (request.Status == LeadStatus.Approved)
        {
            lead.ApprovedAtUtc = DateTimeOffset.UtcNow;
        }

        _db.LeadStatusHistories.Add(new LeadStatusHistory
        {
            LeadId = lead.Id,
            FromStatus = oldStatus,
            ToStatus = request.Status,
            Note = string.IsNullOrWhiteSpace(request.Note)
                ? $"Status updated manually from {oldStatus.ToDisplayLabel()} to {request.Status.ToDisplayLabel()}."
                : request.Note.Trim(),
            ChangedAtUtc = DateTimeOffset.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        return lead.ToDto();
    }

    public async Task<LeadDto?> UpdateLeadAsync(Guid id, UpdateLeadDraftsRequest request, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads
            .Include(l => l.StatusHistory)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

        if (lead is null) return null;

        // Enforce LinkedIn-only URLs if user edits any URL field
        if (!string.IsNullOrWhiteSpace(request.LinkedInProfileUrl) && request.LinkedInProfileUrl != Lead.NotVerified)
        {
            var v = LinkedInUrlValidator.Validate(request.LinkedInProfileUrl);
            if (!v.IsValid || v.UrlType != LinkedInUrlType.Profile)
                throw new InvalidOperationException(v.ErrorMessage ?? "Invalid LinkedIn profile URL.");
            lead.LinkedInProfileUrl = v.CanonicalUrl;
            lead.CanonicalProfileKey = v.CanonicalKey;
        }

        if (!string.IsNullOrWhiteSpace(request.LinkedInCompanyUrl) && request.LinkedInCompanyUrl != Lead.NotVerified)
        {
            var v = LinkedInUrlValidator.Validate(request.LinkedInCompanyUrl);
            if (!v.IsValid || v.UrlType != LinkedInUrlType.Company)
                throw new InvalidOperationException(v.ErrorMessage ?? "Invalid LinkedIn company URL.");
            lead.LinkedInCompanyUrl = v.CanonicalUrl;
            lead.CanonicalCompanyKey = v.CanonicalKey;
        }

        if (!string.IsNullOrWhiteSpace(request.LinkedInPostUrl) && request.LinkedInPostUrl != Lead.NotVerified)
        {
            var v = LinkedInUrlValidator.Validate(request.LinkedInPostUrl);
            if (!v.IsValid || v.UrlType != LinkedInUrlType.Post)
                throw new InvalidOperationException(v.ErrorMessage ?? "Invalid LinkedIn post URL.");
            lead.LinkedInPostUrl = v.CanonicalUrl;
            lead.CanonicalPostKey = v.CanonicalKey;
        }

        if (request.ConnectionRequestDraft is not null)
            lead.ConnectionRequestDraft = LinkedInUrlValidator.EnforceConnectionRequestLimit(request.ConnectionRequestDraft);
        if (request.FollowUpMessageDraft is not null)
            lead.FollowUpMessageDraft = request.FollowUpMessageDraft.Trim();
        if (request.RecommendedNextAction is not null)
            lead.RecommendedNextAction = request.RecommendedNextAction.Trim();
        if (request.Notes is not null)
            lead.Notes = request.Notes.Trim();
        if (!string.IsNullOrWhiteSpace(request.PersonName))
            lead.PersonName = request.PersonName.Trim();
        if (!string.IsNullOrWhiteSpace(request.JobTitle))
            lead.JobTitle = request.JobTitle.Trim();
        if (!string.IsNullOrWhiteSpace(request.CompanyName))
        {
            lead.CompanyName = request.CompanyName.Trim();
            lead.NormalizedCompanyNameKey = LinkedInUrlValidator.NormalizeCompanyName(lead.CompanyName);
        }
        if (!string.IsNullOrWhiteSpace(request.Country))
            lead.Country = request.Country.Trim();
        if (!string.IsNullOrWhiteSpace(request.Evidence))
            lead.Evidence = request.Evidence.Trim();
        if (!string.IsNullOrWhiteSpace(request.TechnologyRequirements))
            lead.TechnologyRequirements = request.TechnologyRequirements.Trim();

        lead.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return lead.ToDto();
    }

    public async Task<LeadDto?> RegenerateDraftsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads
            .Include(l => l.StatusHistory)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

        if (lead is null) return null;

        var (conn, follow, next, generator) = await _qualificationService.RegenerateDraftsAsync(lead, cancellationToken);
        lead.ConnectionRequestDraft = LinkedInUrlValidator.EnforceConnectionRequestLimit(conn);
        lead.FollowUpMessageDraft = follow;
        lead.RecommendedNextAction = next;
        lead.DraftGenerator = generator;
        lead.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return lead.ToDto();
    }

    public async Task<bool> DeleteLeadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads.FindAsync([id], cancellationToken);
        if (lead is null) return false;
        _db.Leads.Remove(lead);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> FlagForRediscoveryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var lead = await _db.Leads.FindAsync([id], cancellationToken);
        if (lead is null) return false;
        lead.IsFlaggedForRediscovery = true;
        lead.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<DiscoveryQueueItemDto>> GetQueueItemsAsync(
        QueueItemStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.DiscoveryQueueItems.AsNoTracking().AsQueryable();
        if (status.HasValue)
            query = query.Where(q => q.Status == status.Value);

        var items = await query
            .OrderByDescending(q => q.EnqueuedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken);

        return items.Select(q => q.ToDto()).ToList();
    }

    public async Task<bool> DeleteQueueItemAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _db.DiscoveryQueueItems.FindAsync([id], cancellationToken);
        if (item is null) return false;
        _db.DiscoveryQueueItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<DiscoveryRunDto>> GetRecentRunsAsync(int take = 20, CancellationToken cancellationToken = default)
    {
        var runs = await _db.DiscoveryRuns
            .AsNoTracking()
            .OrderByDescending(r => r.StartedAtUtc)
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(cancellationToken);

        return runs.Select(r => r.ToDto()).ToList();
    }
}
