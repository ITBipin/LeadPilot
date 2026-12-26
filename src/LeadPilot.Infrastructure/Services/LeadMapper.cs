using LeadPilot.Application.DTOs;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;

namespace LeadPilot.Infrastructure.Services;

public static class LeadMapper
{
    public static string ToDisplayLabel(this LeadStatus status) => status switch
    {
        LeadStatus.NewLead => "New Lead",
        LeadStatus.Approved => "Approved",
        LeadStatus.ConnectionRequestSent => "Connection Request Sent",
        LeadStatus.Connected => "Connected",
        LeadStatus.MessageSent => "Message Sent",
        LeadStatus.Replied => "Replied",
        LeadStatus.FollowUpRequired => "Follow-up Required",
        LeadStatus.Interested => "Interested",
        LeadStatus.MeetingScheduled => "Meeting Scheduled",
        LeadStatus.Converted => "Converted",
        LeadStatus.Rejected => "Rejected",
        _ => status.ToString()
    };

    public static LeadDto ToDto(this Lead lead)
    {
        var total100 = lead.RelevanceScore + lead.RequirementsEvidenceScore + lead.CollaborationFitScore +
                       lead.CompanyRelevanceScore + lead.DecisionMakerScore + lead.ActivityRecencyScore;

        var history = (lead.StatusHistory ?? [])
            .OrderByDescending(h => h.ChangedAtUtc)
            .Select(h => new LeadStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.FromStatus?.ToDisplayLabel(),
                h.ToStatus,
                h.ToStatus.ToDisplayLabel(),
                h.Note,
                h.ChangedAtUtc))
            .ToList();

        return new LeadDto(
            Id: lead.Id,
            PersonName: lead.PersonName,
            JobTitle: lead.JobTitle,
            CompanyName: lead.CompanyName,
            Country: lead.Country,
            LinkedInProfileUrl: lead.LinkedInProfileUrl,
            LinkedInCompanyUrl: lead.LinkedInCompanyUrl,
            LinkedInPostUrl: lead.LinkedInPostUrl,
            Evidence: lead.Evidence,
            TechnologyRequirements: lead.TechnologyRequirements,
            LeadScore: lead.LeadScore,
            ConnectionRequestDraft: lead.ConnectionRequestDraft,
            ConnectionRequestLength: lead.ConnectionRequestDraft.Length,
            FollowUpMessageDraft: lead.FollowUpMessageDraft,
            RecommendedNextAction: lead.RecommendedNextAction,
            ScoreBreakdown: new LeadScoreBreakdownDto(
                lead.RelevanceScore,
                lead.RequirementsEvidenceScore,
                lead.CollaborationFitScore,
                lead.CompanyRelevanceScore,
                lead.DecisionMakerScore,
                lead.ActivityRecencyScore,
                total100,
                lead.ScoreExplanation),
            Status: lead.Status,
            StatusLabel: lead.Status.ToDisplayLabel(),
            SourceType: lead.SourceType,
            DraftGenerator: lead.DraftGenerator,
            SourceSnippet: lead.SourceSnippet,
            ActivityDateUtc: lead.ActivityDateUtc,
            Notes: lead.Notes,
            DiscoveryRunId: lead.DiscoveryRunId,
            IsDuplicateCompany: lead.IsDuplicateCompany,
            IsFlaggedForRediscovery: lead.IsFlaggedForRediscovery,
            DiscoveredAtUtc: lead.DiscoveredAtUtc,
            UpdatedAtUtc: lead.UpdatedAtUtc,
            ApprovedAtUtc: lead.ApprovedAtUtc,
            LastStatusChangedAtUtc: lead.LastStatusChangedAtUtc,
            StatusHistory: history);
    }

    public static DiscoveryRunDto ToDto(this DiscoveryRun run) => new(
        run.Id,
        run.TriggerType,
        run.ScheduledSlotIst,
        run.StartedAtUtc,
        run.CompletedAtUtc,
        run.Status,
        run.ItemsInspected,
        run.LeadsQualified,
        run.DuplicatesSkipped,
        run.InvalidOrRejectedSkipped,
        run.DailyTarget,
        run.DailyTotalAfterRun,
        run.Summary,
        run.Notes);

    public static DiscoveryQueueItemDto ToDto(this DiscoveryQueueItem q) => new(
        q.Id,
        q.LinkedInUrl,
        q.CanonicalUrl,
        q.UrlType,
        q.PersonName,
        q.JobTitle,
        q.CompanyName,
        q.Country,
        q.LinkedInCompanyUrl,
        q.LinkedInPostUrl,
        q.RawContent,
        q.ActivityDateUtc,
        q.SourceType,
        q.Status,
        q.OutcomeMessage,
        q.ResultingLeadId,
        q.EnqueuedAtUtc,
        q.ProcessedAtUtc);
}
