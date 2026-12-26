using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;
using LeadPilot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LeadPilot.Infrastructure.Services;

public class DiscoveryOrchestrator : IDiscoveryOrchestrator
{
    private readonly LeadPilotDbContext _db;
    private readonly ILeadQualificationService _qualificationService;
    private readonly ISettingsStore _settingsStore;
    private readonly IEnumerable<ILinkedInSourceProvider> _sourceProviders;
    private readonly ILogger<DiscoveryOrchestrator> _logger;

    public DiscoveryOrchestrator(
        LeadPilotDbContext db,
        ILeadQualificationService qualificationService,
        ISettingsStore settingsStore,
        IEnumerable<ILinkedInSourceProvider> sourceProviders,
        ILogger<DiscoveryOrchestrator> logger)
    {
        _db = db;
        _qualificationService = qualificationService;
        _settingsStore = settingsStore;
        _sourceProviders = sourceProviders;
        _logger = logger;
    }

    public async Task<IReadOnlyList<IntakeItemResultDto>> IntakeAsync(
        BulkIntakeRequest request,
        CancellationToken cancellationToken = default)
    {
        var results = new List<IntakeItemResultDto>();
        if (request.Items.Count == 0) return results;

        DiscoveryRun? run = null;
        var settings = await _settingsStore.GetRuntimeSettingsAsync(cancellationToken);
        var (dayStart, dayEnd) = IstScheduleHelper.GetTodayIstBoundsUtc(DateTimeOffset.UtcNow);
        var todayCount = await _db.Leads.CountAsync(
            l => l.DiscoveredAtUtc >= dayStart && l.DiscoveredAtUtc < dayEnd, cancellationToken);

        if (request.ProcessImmediately)
        {
            run = new DiscoveryRun
            {
                TriggerType = request.Items.Count > 1 ? "BulkIntake" : "ManualIntake",
                ScheduledSlotIst = "Manual",
                DailyTarget = settings.DailyTarget,
                Status = DiscoveryRunStatus.Running
            };
            _db.DiscoveryRuns.Add(run);
            await _db.SaveChangesAsync(cancellationToken);
        }

        foreach (var item in request.Items)
        {
            var validation = LinkedInUrlValidator.Validate(item.LinkedInUrl);
            if (!validation.IsValid)
            {
                if (run is not null) run.InvalidOrRejectedSkipped++;
                results.Add(new IntakeItemResultDto(
                    InputUrl: item.LinkedInUrl,
                    Accepted: false,
                    IsDuplicate: false,
                    IsQualified: false,
                    Status: "Rejected",
                    Message: validation.ErrorMessage ?? "Invalid LinkedIn URL.",
                    Lead: null,
                    QueueItemId: null));
                continue;
            }

            // Validate optional secondary LinkedIn URLs if supplied
            string canonicalProfile = validation.UrlType == LinkedInUrlType.Profile ? validation.CanonicalUrl : Lead.NotVerified;
            string canonicalCompany = validation.UrlType == LinkedInUrlType.Company ? validation.CanonicalUrl : Lead.NotVerified;
            string canonicalPost = validation.UrlType == LinkedInUrlType.Post ? validation.CanonicalUrl : Lead.NotVerified;
            string? profileKey = validation.UrlType == LinkedInUrlType.Profile ? validation.CanonicalKey : null;
            string? companyKey = validation.UrlType == LinkedInUrlType.Company ? validation.CanonicalKey : null;
            string? postKey = validation.UrlType == LinkedInUrlType.Post ? validation.CanonicalKey : null;

            if (!string.IsNullOrWhiteSpace(item.LinkedInCompanyUrl))
            {
                var cv = LinkedInUrlValidator.Validate(item.LinkedInCompanyUrl);
                if (!cv.IsValid || cv.UrlType != LinkedInUrlType.Company)
                {
                    if (run is not null) run.InvalidOrRejectedSkipped++;
                    results.Add(new IntakeItemResultDto(
                        item.LinkedInUrl, false, false, false, "Rejected",
                        $"LinkedIn company URL invalid: {cv.ErrorMessage ?? "Must be a linkedin.com/company/... URL."}", null, null));
                    continue;
                }
                canonicalCompany = cv.CanonicalUrl;
                companyKey = cv.CanonicalKey;
            }

            if (!string.IsNullOrWhiteSpace(item.LinkedInPostUrl))
            {
                var pv = LinkedInUrlValidator.Validate(item.LinkedInPostUrl);
                if (!pv.IsValid || pv.UrlType != LinkedInUrlType.Post)
                {
                    if (run is not null) run.InvalidOrRejectedSkipped++;
                    results.Add(new IntakeItemResultDto(
                        item.LinkedInUrl, false, false, false, "Rejected",
                        $"LinkedIn post URL invalid: {pv.ErrorMessage ?? "Must be a linkedin.com/posts/... or /feed/update/... URL."}", null, null));
                    continue;
                }
                canonicalPost = pv.CanonicalUrl;
                postKey = pv.CanonicalKey;
            }

            var queueItem = new DiscoveryQueueItem
            {
                LinkedInUrl = item.LinkedInUrl.Trim(),
                CanonicalUrl = validation.CanonicalUrl,
                UrlType = validation.UrlType,
                PersonName = item.PersonName?.Trim(),
                JobTitle = item.JobTitle?.Trim(),
                CompanyName = item.CompanyName?.Trim(),
                Country = item.Country?.Trim(),
                LinkedInCompanyUrl = canonicalCompany == Lead.NotVerified ? null : canonicalCompany,
                LinkedInPostUrl = canonicalPost == Lead.NotVerified ? null : canonicalPost,
                RawContent = item.RawContent?.Trim(),
                ActivityDateUtc = item.ActivityDateUtc,
                SourceType = request.Items.Count > 1 ? DiscoverySourceType.BulkImport : DiscoverySourceType.ManualIntake,
                Status = QueueItemStatus.Pending
            };

            _db.DiscoveryQueueItems.Add(queueItem);
            await _db.SaveChangesAsync(cancellationToken);

            if (!request.ProcessImmediately)
            {
                results.Add(new IntakeItemResultDto(
                    item.LinkedInUrl, true, false, false, "Queued",
                    "Added to the LinkedIn discovery queue for the next scheduled run (08:00 / 13:30 / 18:00 IST).",
                    null, queueItem.Id));
                continue;
            }

            run!.ItemsInspected++;
            var outcome = await ProcessSingleCandidateAsync(
                queueItem,
                new RawLinkedInCandidate(
                    SourceUrl: validation.CanonicalUrl,
                    UrlType: validation.UrlType,
                    PersonName: queueItem.PersonName,
                    JobTitle: queueItem.JobTitle,
                    CompanyName: queueItem.CompanyName,
                    Country: queueItem.Country,
                    LinkedInProfileUrl: canonicalProfile == Lead.NotVerified ? null : canonicalProfile,
                    LinkedInCompanyUrl: canonicalCompany == Lead.NotVerified ? null : canonicalCompany,
                    LinkedInPostUrl: canonicalPost == Lead.NotVerified ? null : canonicalPost,
                    RawContent: queueItem.RawContent,
                    ActivityDateUtc: queueItem.ActivityDateUtc,
                    SourceType: queueItem.SourceType),
                canonicalProfile, canonicalCompany, canonicalPost,
                profileKey, companyKey, postKey,
                run,
                item.AllowRediscovery,
                cancellationToken);

            if (outcome.IsQualified) todayCount++;
            results.Add(outcome);
        }

        if (run is not null)
        {
            run.CompletedAtUtc = DateTimeOffset.UtcNow;
            run.DailyTotalAfterRun = todayCount;
            run.Status = run.InvalidOrRejectedSkipped > 0 && run.LeadsQualified == 0
                ? DiscoveryRunStatus.CompletedWithWarnings
                : DiscoveryRunStatus.Completed;
            run.Summary =
                $"Inspected {run.ItemsInspected} LinkedIn item(s): {run.LeadsQualified} qualified, " +
                $"{run.DuplicatesSkipped} duplicate(s) skipped, {run.InvalidOrRejectedSkipped} rejected. " +
                $"Daily verified total: {todayCount}/{settings.DailyTarget}.";
            await _db.SaveChangesAsync(cancellationToken);
        }

        return results;
    }

    public async Task<DiscoveryRunDto> RunDiscoveryAsync(
        string triggerType,
        string scheduledSlotIst,
        bool forceReprocessPending = true,
        CancellationToken cancellationToken = default)
    {
        var settings = await _settingsStore.GetRuntimeSettingsAsync(cancellationToken);
        var (dayStart, dayEnd) = IstScheduleHelper.GetTodayIstBoundsUtc(DateTimeOffset.UtcNow);
        var todayQualified = await _db.Leads.CountAsync(
            l => l.DiscoveredAtUtc >= dayStart && l.DiscoveredAtUtc < dayEnd, cancellationToken);

        var run = new DiscoveryRun
        {
            TriggerType = triggerType,
            ScheduledSlotIst = scheduledSlotIst,
            DailyTarget = settings.DailyTarget,
            Status = DiscoveryRunStatus.Running
        };
        _db.DiscoveryRuns.Add(run);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            int remainingDailyBudget = Math.Max(0, settings.DailyTarget - todayQualified);

            // 1. Optional permitted official LinkedIn API candidates (disabled unless configured)
            if (remainingDailyBudget > 0)
            {
                foreach (var provider in _sourceProviders)
                {
                    var externalCandidates = await provider.FetchPermittedCandidatesAsync(remainingDailyBudget, cancellationToken);
                    foreach (var cand in externalCandidates)
                    {
                        var val = LinkedInUrlValidator.Validate(cand.SourceUrl);
                        if (!val.IsValid)
                        {
                            run.InvalidOrRejectedSkipped++;
                            continue;
                        }

                        var existsInQueue = await _db.DiscoveryQueueItems
                            .AnyAsync(q => q.CanonicalUrl == val.CanonicalUrl && q.Status == QueueItemStatus.Pending, cancellationToken);
                        if (!existsInQueue)
                        {
                            _db.DiscoveryQueueItems.Add(new DiscoveryQueueItem
                            {
                                LinkedInUrl = val.CanonicalUrl,
                                CanonicalUrl = val.CanonicalUrl,
                                UrlType = val.UrlType,
                                PersonName = cand.PersonName,
                                JobTitle = cand.JobTitle,
                                CompanyName = cand.CompanyName,
                                Country = cand.Country,
                                LinkedInCompanyUrl = cand.LinkedInCompanyUrl,
                                LinkedInPostUrl = cand.LinkedInPostUrl,
                                RawContent = cand.RawContent,
                                ActivityDateUtc = cand.ActivityDateUtc,
                                SourceType = DiscoverySourceType.OfficialLinkedInApi,
                                Status = QueueItemStatus.Pending
                            });
                        }
                    }
                }
                await _db.SaveChangesAsync(cancellationToken);
            }

            // 2. Process pending items from the compliant LinkedIn-only discovery queue
            if (forceReprocessPending && remainingDailyBudget > 0)
            {
                var pendingItems = await _db.DiscoveryQueueItems
                    .Where(q => q.Status == QueueItemStatus.Pending)
                    .OrderBy(q => q.EnqueuedAtUtc)
                    .Take(Math.Max(remainingDailyBudget * 3, 30))
                    .ToListAsync(cancellationToken);

                foreach (var q in pendingItems)
                {
                    if (remainingDailyBudget <= 0) break;

                    run.ItemsInspected++;
                    var val = LinkedInUrlValidator.Validate(q.CanonicalUrl);
                    if (!val.IsValid)
                    {
                        q.Status = QueueItemStatus.Rejected;
                        q.OutcomeMessage = val.ErrorMessage ?? "Invalid LinkedIn URL.";
                        q.ProcessedAtUtc = DateTimeOffset.UtcNow;
                        run.InvalidOrRejectedSkipped++;
                        continue;
                    }

                    string canonicalProfile = val.UrlType == LinkedInUrlType.Profile ? val.CanonicalUrl : Lead.NotVerified;
                    string canonicalCompany = val.UrlType == LinkedInUrlType.Company ? val.CanonicalUrl : (q.LinkedInCompanyUrl ?? Lead.NotVerified);
                    string canonicalPost = val.UrlType == LinkedInUrlType.Post ? val.CanonicalUrl : (q.LinkedInPostUrl ?? Lead.NotVerified);

                    var profileKey = val.UrlType == LinkedInUrlType.Profile ? val.CanonicalKey : null;
                    var companyKey = canonicalCompany != Lead.NotVerified ? LinkedInUrlValidator.Validate(canonicalCompany).CanonicalKey : null;
                    var postKey = canonicalPost != Lead.NotVerified ? LinkedInUrlValidator.Validate(canonicalPost).CanonicalKey : null;

                    var outcome = await ProcessSingleCandidateAsync(
                        q,
                        new RawLinkedInCandidate(
                            q.CanonicalUrl, val.UrlType, q.PersonName, q.JobTitle, q.CompanyName, q.Country,
                            canonicalProfile == Lead.NotVerified ? null : canonicalProfile,
                            canonicalCompany == Lead.NotVerified ? null : canonicalCompany,
                            canonicalPost == Lead.NotVerified ? null : canonicalPost,
                            q.RawContent, q.ActivityDateUtc, DiscoverySourceType.ScheduledQueue),
                        canonicalProfile, canonicalCompany, canonicalPost,
                        profileKey, companyKey, postKey,
                        run,
                        allowRediscovery: false,
                        cancellationToken);

                    if (outcome.IsQualified)
                    {
                        remainingDailyBudget--;
                        todayQualified++;
                    }
                }
            }

            run.CompletedAtUtc = DateTimeOffset.UtcNow;
            run.DailyTotalAfterRun = todayQualified;
            run.Status = run.ItemsInspected == 0
                ? DiscoveryRunStatus.CompletedWithWarnings
                : DiscoveryRunStatus.Completed;

            run.Summary = run.ItemsInspected == 0
                ? $"Run completed honestly with 0 new leads ({todayQualified}/{settings.DailyTarget} verified today). No pending LinkedIn-only queue items were found. Add verified LinkedIn posts/profiles via Intake or Search Launcher."
                : $"Processed {run.ItemsInspected} LinkedIn item(s): {run.LeadsQualified} qualified, {run.DuplicatesSkipped} duplicate(s), {run.InvalidOrRejectedSkipped} rejected. Today: {todayQualified}/{settings.DailyTarget}.";

            await _db.SaveChangesAsync(cancellationToken);
            return run.ToDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Discovery run {RunId} failed", run.Id);
            run.Status = DiscoveryRunStatus.Failed;
            run.CompletedAtUtc = DateTimeOffset.UtcNow;
            run.Summary = $"Run failed: {ex.Message}";
            await _db.SaveChangesAsync(cancellationToken);
            return run.ToDto();
        }
    }

    private async Task<IntakeItemResultDto> ProcessSingleCandidateAsync(
        DiscoveryQueueItem queueItem,
        RawLinkedInCandidate candidate,
        string canonicalProfile,
        string canonicalCompany,
        string canonicalPost,
        string? profileKey,
        string? companyKey,
        string? postKey,
        DiscoveryRun run,
        bool allowRediscovery,
        CancellationToken ct)
    {
        // Duplicate prevention: never show the same LinkedIn profile or post repeatedly (unless flagged for rediscovery)
        Lead? existingProfileOrPost = null;
        if (profileKey is not null)
        {
            existingProfileOrPost = await _db.Leads
                .FirstOrDefaultAsync(l => l.CanonicalProfileKey == profileKey, ct);
        }
        if (existingProfileOrPost is null && postKey is not null)
        {
            existingProfileOrPost = await _db.Leads
                .FirstOrDefaultAsync(l => l.CanonicalPostKey == postKey, ct);
        }

        if (existingProfileOrPost is not null && !allowRediscovery && !existingProfileOrPost.IsFlaggedForRediscovery)
        {
            queueItem.Status = QueueItemStatus.Duplicate;
            queueItem.OutcomeMessage = $"Duplicate skipped: matches existing lead '{existingProfileOrPost.PersonName}' ({existingProfileOrPost.Status.ToDisplayLabel()}).";
            queueItem.ResultingLeadId = existingProfileOrPost.Id;
            queueItem.ProcessedAtUtc = DateTimeOffset.UtcNow;
            run.DuplicatesSkipped++;
            await _db.SaveChangesAsync(ct);

            return new IntakeItemResultDto(
                queueItem.LinkedInUrl, true, true, false, "Duplicate",
                queueItem.OutcomeMessage, existingProfileOrPost.ToDto(), queueItem.Id);
        }

        // Qualify and generate personalized drafts
        var analysis = await _qualificationService.QualifyAndDraftAsync(
            new LeadQualificationInput(candidate, canonicalProfile, canonicalCompany, canonicalPost),
            ct);

        if (!analysis.IsQualified)
        {
            queueItem.Status = QueueItemStatus.Rejected;
            queueItem.OutcomeMessage = analysis.RejectionReason ?? "Did not meet qualification criteria.";
            queueItem.ProcessedAtUtc = DateTimeOffset.UtcNow;
            run.InvalidOrRejectedSkipped++;
            await _db.SaveChangesAsync(ct);

            return new IntakeItemResultDto(
                queueItem.LinkedInUrl, true, false, false, "Disqualified",
                queueItem.OutcomeMessage, null, queueItem.Id);
        }

        // Identify duplicate company (still allowed if a different decision maker, clearly flagged!)
        var normCompany = LinkedInUrlValidator.NormalizeCompanyName(analysis.CompanyName);
        bool isDuplicateCompany = false;
        if (!string.IsNullOrEmpty(companyKey))
        {
            isDuplicateCompany = await _db.Leads.AnyAsync(l => l.CanonicalCompanyKey == companyKey, ct);
        }
        if (!isDuplicateCompany && !string.IsNullOrEmpty(normCompany))
        {
            isDuplicateCompany = await _db.Leads.AnyAsync(l => l.NormalizedCompanyNameKey == normCompany, ct);
        }

        if (existingProfileOrPost is not null && (allowRediscovery || existingProfileOrPost.IsFlaggedForRediscovery))
        {
            // Update rediscovered lead while preserving historical status entries!
            existingProfileOrPost.Evidence = analysis.Evidence;
            existingProfileOrPost.TechnologyRequirements = analysis.TechnologyRequirements;
            existingProfileOrPost.LeadScore = analysis.LeadScore;
            existingProfileOrPost.RelevanceScore = analysis.RelevanceScore;
            existingProfileOrPost.RequirementsEvidenceScore = analysis.RequirementsEvidenceScore;
            existingProfileOrPost.CollaborationFitScore = analysis.CollaborationFitScore;
            existingProfileOrPost.CompanyRelevanceScore = analysis.CompanyRelevanceScore;
            existingProfileOrPost.DecisionMakerScore = analysis.DecisionMakerScore;
            existingProfileOrPost.ActivityRecencyScore = analysis.ActivityRecencyScore;
            existingProfileOrPost.ScoreExplanation = analysis.ScoreExplanation;
            existingProfileOrPost.ConnectionRequestDraft = LinkedInUrlValidator.EnforceConnectionRequestLimit(analysis.ConnectionRequestDraft);
            existingProfileOrPost.FollowUpMessageDraft = analysis.FollowUpMessageDraft;
            existingProfileOrPost.RecommendedNextAction = analysis.RecommendedNextAction;
            existingProfileOrPost.DraftGenerator = analysis.GeneratorUsed;
            existingProfileOrPost.IsFlaggedForRediscovery = false;
            existingProfileOrPost.UpdatedAtUtc = DateTimeOffset.UtcNow;
            existingProfileOrPost.SourceSnippet = TruncateSnippet(candidate.RawContent);

            _db.LeadStatusHistories.Add(new LeadStatusHistory
            {
                LeadId = existingProfileOrPost.Id,
                FromStatus = existingProfileOrPost.Status,
                ToStatus = existingProfileOrPost.Status,
                Note = "Lead manually rediscovered & re-scored; previous status preserved."
            });

            queueItem.Status = QueueItemStatus.Processed;
            queueItem.OutcomeMessage = $"Rediscovered and refreshed existing lead ({analysis.LeadScore}/10).";
            queueItem.ResultingLeadId = existingProfileOrPost.Id;
            queueItem.ProcessedAtUtc = DateTimeOffset.UtcNow;
            run.LeadsQualified++;
            await _db.SaveChangesAsync(ct);

            return new IntakeItemResultDto(
                queueItem.LinkedInUrl, true, false, true, "Rediscovered",
                queueItem.OutcomeMessage, existingProfileOrPost.ToDto(), queueItem.Id);
        }

        var lead = new Lead
        {
            PersonName = analysis.PersonName,
            JobTitle = analysis.JobTitle,
            CompanyName = analysis.CompanyName,
            Country = analysis.Country,
            LinkedInProfileUrl = canonicalProfile,
            LinkedInCompanyUrl = canonicalCompany,
            LinkedInPostUrl = canonicalPost,
            CanonicalProfileKey = profileKey,
            CanonicalCompanyKey = companyKey,
            CanonicalPostKey = postKey,
            NormalizedCompanyNameKey = string.IsNullOrEmpty(normCompany) ? null : normCompany,
            Evidence = analysis.Evidence,
            TechnologyRequirements = analysis.TechnologyRequirements,
            LeadScore = analysis.LeadScore,
            RelevanceScore = analysis.RelevanceScore,
            RequirementsEvidenceScore = analysis.RequirementsEvidenceScore,
            CollaborationFitScore = analysis.CollaborationFitScore,
            CompanyRelevanceScore = analysis.CompanyRelevanceScore,
            DecisionMakerScore = analysis.DecisionMakerScore,
            ActivityRecencyScore = analysis.ActivityRecencyScore,
            ScoreExplanation = analysis.ScoreExplanation,
            ConnectionRequestDraft = LinkedInUrlValidator.EnforceConnectionRequestLimit(analysis.ConnectionRequestDraft),
            FollowUpMessageDraft = analysis.FollowUpMessageDraft,
            RecommendedNextAction = analysis.RecommendedNextAction,
            DraftGenerator = analysis.GeneratorUsed,
            SourceSnippet = TruncateSnippet(candidate.RawContent),
            ActivityDateUtc = candidate.ActivityDateUtc,
            Status = LeadStatus.NewLead,
            SourceType = candidate.SourceType,
            DiscoveryRunId = run.Id,
            IsDuplicateCompany = isDuplicateCompany,
            DiscoveredAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow,
            LastStatusChangedAtUtc = DateTimeOffset.UtcNow
        };

        lead.StatusHistory.Add(new LeadStatusHistory
        {
            LeadId = lead.Id,
            FromStatus = null,
            ToStatus = LeadStatus.NewLead,
            Note = $"Qualified via {analysis.GeneratorUsed} with score {analysis.LeadScore}/10."
        });

        _db.Leads.Add(lead);

        queueItem.Status = QueueItemStatus.Processed;
        queueItem.OutcomeMessage = $"Qualified as New Lead ({analysis.LeadScore}/10).{(isDuplicateCompany ? " Note: existing company match flagged." : "")}";
        queueItem.ResultingLeadId = lead.Id;
        queueItem.ProcessedAtUtc = DateTimeOffset.UtcNow;
        run.LeadsQualified++;

        await _db.SaveChangesAsync(ct);

        return new IntakeItemResultDto(
            queueItem.LinkedInUrl, true, false, true, "Qualified",
            queueItem.OutcomeMessage, lead.ToDto(), queueItem.Id);
    }

    private static string? TruncateSnippet(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var clean = text.Trim();
        return clean.Length <= 2000 ? clean : clean[..1997] + "…";
    }
}
