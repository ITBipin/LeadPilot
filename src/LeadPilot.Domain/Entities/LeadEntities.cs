using LeadPilot.Domain.Enums;

namespace LeadPilot.Domain.Entities;

public class Lead
{
    public const string NotVerified = "Not verified";
    public const int MaxConnectionRequestLength = 300;

    public Guid Id { get; set; } = Guid.NewGuid();

    // Required 13 Lead Information Fields
    public string PersonName { get; set; } = NotVerified;
    public string JobTitle { get; set; } = NotVerified;
    public string CompanyName { get; set; } = NotVerified;
    public string Country { get; set; } = NotVerified;
    public string LinkedInProfileUrl { get; set; } = NotVerified;
    public string LinkedInCompanyUrl { get; set; } = NotVerified;
    public string LinkedInPostUrl { get; set; } = NotVerified;
    public string Evidence { get; set; } = NotVerified;
    public string TechnologyRequirements { get; set; } = NotVerified;
    public int LeadScore { get; set; } // 1..10
    public string ConnectionRequestDraft { get; set; } = string.Empty; // Max 300 chars
    public string FollowUpMessageDraft { get; set; } = string.Empty;
    public string RecommendedNextAction { get; set; } = "Review lead details and verify on LinkedIn before connecting.";

    // Canonical deduplication keys (lowercase normalized)
    public string? CanonicalProfileKey { get; set; }
    public string? CanonicalCompanyKey { get; set; }
    public string? CanonicalPostKey { get; set; }
    public string? NormalizedCompanyNameKey { get; set; }

    // Score breakdown (stored as structured ints matching qualification criteria)
    public int RelevanceScore { get; set; }           // 0..25 -> mapped to 1..10 total
    public int RequirementsEvidenceScore { get; set; }// 0..25
    public int CollaborationFitScore { get; set; }    // 0..15
    public int CompanyRelevanceScore { get; set; }    // 0..15
    public int DecisionMakerScore { get; set; }       // 0..10
    public int ActivityRecencyScore { get; set; }     // 0..10
    public string ScoreExplanation { get; set; } = string.Empty;

    // Metadata & workflow
    public LeadStatus Status { get; set; } = LeadStatus.NewLead;
    public DiscoverySourceType SourceType { get; set; } = DiscoverySourceType.ManualIntake;
    public string DraftGenerator { get; set; } = "LocalHeuristic";
    public string? SourceSnippet { get; set; }
    public DateTimeOffset? ActivityDateUtc { get; set; }
    public string? Notes { get; set; }
    public Guid? DiscoveryRunId { get; set; }
    public DiscoveryRun? DiscoveryRun { get; set; }
    public bool IsDuplicateCompany { get; set; }
    public bool IsFlaggedForRediscovery { get; set; }
    public DateTimeOffset DiscoveredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? LastStatusChangedAtUtc { get; set; }

    public ICollection<LeadStatusHistory> StatusHistory { get; set; } = new List<LeadStatusHistory>();
}

public class LeadStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LeadId { get; set; }
    public Lead Lead { get; set; } = null!;
    public LeadStatus? FromStatus { get; set; }
    public LeadStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class DiscoveryQueueItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string LinkedInUrl { get; set; } = string.Empty;
    public string CanonicalUrl { get; set; } = string.Empty;
    public LinkedInUrlType UrlType { get; set; }

    // Optional user-supplied context pasted from viewing LinkedIn manually
    public string? PersonName { get; set; }
    public string? JobTitle { get; set; }
    public string? CompanyName { get; set; }
    public string? Country { get; set; }
    public string? LinkedInCompanyUrl { get; set; }
    public string? LinkedInPostUrl { get; set; }
    public string? RawContent { get; set; }
    public DateTimeOffset? ActivityDateUtc { get; set; }

    public DiscoverySourceType SourceType { get; set; } = DiscoverySourceType.ManualIntake;
    public QueueItemStatus Status { get; set; } = QueueItemStatus.Pending;
    public string? OutcomeMessage { get; set; }
    public Guid? ResultingLeadId { get; set; }
    public DateTimeOffset EnqueuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAtUtc { get; set; }
}

public class DiscoveryRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TriggerType { get; set; } = "Scheduled"; // Scheduled | Manual
    public string ScheduledSlotIst { get; set; } = "Manual"; // 08:00 IST | 13:30 IST | 18:00 IST | Manual
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DiscoveryRunStatus Status { get; set; } = DiscoveryRunStatus.Running;
    public int ItemsInspected { get; set; }
    public int LeadsQualified { get; set; }
    public int DuplicatesSkipped { get; set; }
    public int InvalidOrRejectedSkipped { get; set; }
    public int DailyTarget { get; set; } = 10;
    public int DailyTotalAfterRun { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? Notes { get; set; }

    public ICollection<Lead> Leads { get; set; } = new List<Lead>();
}

public class AppSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsEncrypted { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class DeveloperProfileConfig
{
    public string ExperienceYears { get; set; } = "9+";
    public string PrimaryRole { get; set; } = "Senior / Lead Full Stack .NET Developer";
    public string[] BackendSkills { get; set; } = ["C#", ".NET 8", "ASP.NET Core", "Web API", "Microservices"];
    public string[] FrontendSkills { get; set; } = ["React", "Angular", "TypeScript", "JavaScript"];
    public string[] DatabaseSkills { get; set; } = ["SQL Server", "MongoDB", "PostgreSQL", "Redis"];
    public string[] CloudSkills { get; set; } = ["Microsoft Azure"];
    public string[] ArchitectureSkills { get; set; } = ["Clean Architecture", "CQRS", "Event-Driven Architecture"];
    public string Availability { get; set; } = "Part-time freelance, remote collaboration";
    public string TargetMarket { get; set; } = "Worldwide";
    public string[] PriorityCountries { get; set; } =
    [
        "USA", "United Kingdom", "Canada", "Germany", "Netherlands", "Ireland",
        "France", "Switzerland", "Sweden", "UAE", "Australia", "Singapore", "India"
    ];
    public string[] TargetRoles { get; set; } =
    [
        "Founder", "Co-founder", "CTO", "CEO", "Technical Director",
        "Engineering Manager", "Project Manager", "Software Agency Owner",
        "Startup Founder", "Technology Consultant", "VP of Engineering", "Head of Engineering"
    ];
    public string[] TargetCompanyTypes { get; set; } =
    [
        "Software development agency", "SaaS startup", "IT consulting",
        "Digital product company", "SMB technology business"
    ];
    public string[] SignalKeywords { get; set; } =
    [
        "C#", ".NET", ".NET 8", "ASP.NET Core", "Web API", "React", "Angular",
        "Azure", "Microservices", "legacy modernization", "API integration",
        "SQL Server", "bug fix", "maintenance", "part-time", "contract",
        "freelance", "consultant", "TypeScript", "PostgreSQL", "MongoDB", "Redis",
        "CQRS", "Clean Architecture", "Event-Driven"
    ];
}
