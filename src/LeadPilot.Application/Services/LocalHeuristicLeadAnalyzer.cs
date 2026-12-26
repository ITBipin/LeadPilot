using System.Text.RegularExpressions;
using LeadPilot.Application.DTOs;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Validation;

namespace LeadPilot.Application.Services;

/// <summary>
/// Deterministic LinkedIn lead qualification and personalized draft generator.
/// Never invents names, URLs, companies, or unverified requirements.
/// Used both as the baseline scoring guardrail and as the fallback when no LLM API key is configured.
/// </summary>
public static class LocalHeuristicLeadAnalyzer
{
    private static readonly (string Keyword, string Display, int Weight)[] TechSignals =
    [
        (".net 8", ".NET 8", 8),
        ("asp.net core", "ASP.NET Core", 8),
        ("asp.net", "ASP.NET", 6),
        ("dotnet", ".NET", 6),
        (".net", ".NET", 6),
        ("c#", "C#", 6),
        ("csharp", "C#", 6),
        ("web api", "Web API", 6),
        ("microservices", "Microservices", 6),
        ("clean architecture", "Clean Architecture", 5),
        ("cqrs", "CQRS", 5),
        ("event-driven", "Event-Driven Architecture", 5),
        ("azure", "Microsoft Azure", 6),
        ("react", "React", 5),
        ("angular", "Angular", 5),
        ("typescript", "TypeScript", 4),
        ("javascript", "JavaScript", 3),
        ("sql server", "SQL Server", 5),
        ("mssql", "SQL Server", 5),
        ("postgresql", "PostgreSQL", 4),
        ("postgres", "PostgreSQL", 4),
        ("mongodb", "MongoDB", 4),
        ("redis", "Redis", 4),
        ("api integration", "API Integrations", 5),
        ("legacy", "Legacy Application Modernization", 5),
        ("modernization", "Legacy Application Modernization", 5),
        ("migration", "System Migration / Modernization", 4),
        ("bug fix", "Bug Fixing & Maintenance", 4),
        ("maintenance", "Maintenance & Support", 4),
        ("performance", "Performance Optimization", 4),
        ("ef core", "Entity Framework Core", 5),
        ("entity framework", "Entity Framework", 4),
        ("blazor", "Blazor", 4),
        ("full stack", "Full Stack Development", 4),
        ("fullstack", "Full Stack Development", 4)
    ];

    private static readonly string[] RequirementSignals =
    [
        "looking for", "seeking", "need a", "need an", "hiring", "contract",
        "freelance", "part-time", "part time", "consultant", "project", "build",
        "help with", "extra hands", "augment", "staff augmentation", "outsourcing",
        "remote developer", "senior developer", "recommendations", "anyone know",
        "dm me", "reach out", "support our", "scale our", "modernize", "refactor",
        "fix", "optimize", "integration", "mvp", "saas", "urgent"
    ];

    private static readonly string[] CollaborationSignals =
    [
        "part-time", "part time", "freelance", "contract", "contractor",
        "consultant", "hourly", "project-based", "project based", "flexible",
        "remote", "short-term", "short term", "fraction", "fractional",
        "retainer", "side project", "outside ir35", "c2c", "b2b"
    ];

    private static readonly string[] FullTimeOnlySignals =
    [
        "full-time only", "full time only", "on-site only", "onsite only",
        "no agencies", "no freelancers", "no contractors", "no c2c", "w2 only",
        "must relocate", "relocation required", "in-office 5 days"
    ];

    private static readonly string[] RecruiterNoiseSignals =
    [
        "recruitment consultant", "talent acquisition", "recruiter", "headhunter",
        "staffing specialist", "technical recruiter", "hr manager", "hiring manager at staffing",
        "we are hiring for our client"
    ];

    private static readonly string[] DecisionMakerTitles =
    [
        "founder", "co-founder", "cofounder", "cto", "chief technology officer",
        "ceo", "chief executive officer", "technical director", "director of engineering",
        "engineering manager", "vp of engineering", "head of engineering",
        "agency owner", "managing director", "owner", "partner", "principal",
        "project manager", "product manager", "technology consultant", "tech lead", "architect"
    ];

    private static readonly string[] CompanyTypeSignals =
    [
        "agency", "saas", "startup", "consulting", "consultancy", "software",
        "digital product", "tech", "studio", "labs", "systems", "solutions", "platform", "cloud"
    ];

    private static readonly string[] CountryLookup =
    [
        "USA", "United States", "UK", "United Kingdom", "Canada", "Germany",
        "Netherlands", "Ireland", "France", "Switzerland", "Sweden", "Norway",
        "Denmark", "Poland", "Spain", "Italy", "UAE", "United Arab Emirates",
        "Dubai", "Australia", "New Zealand", "Singapore", "India", "Europe"
    ];

    public static QualificationAnalysisResult Analyze(LeadQualificationInput input, int minimumScore = 4)
    {
        var c = input.Candidate;
        var personName = CleanOrNotVerified(c.PersonName);
        var jobTitle = CleanOrNotVerified(c.JobTitle);
        var companyName = CleanOrNotVerified(c.CompanyName);
        var country = CleanOrNotVerified(c.Country);

        var rawText = (c.RawContent ?? string.Empty).Trim();
        var combinedLower = $"{jobTitle} {companyName} {rawText}".ToLowerInvariant();
        var titleLower = jobTitle.ToLowerInvariant();

        // Check if country can be identified strictly from explicit text (never guessed!)
        if (country == Lead.NotVerified && !string.IsNullOrWhiteSpace(rawText))
        {
            foreach (var candidateCountry in CountryLookup)
            {
                if (Regex.IsMatch(rawText, $@"\b{Regex.Escape(candidateCountry)}\b", RegexOptions.IgnoreCase))
                {
                    country = NormalizeCountry(candidateCountry);
                    break;
                }
            }
        }
        else if (country != Lead.NotVerified)
        {
            country = NormalizeCountry(country);
        }

        // Recruiter exclusion check (unless explicit client-side project need is mentioned)
        bool isRecruiter = RecruiterNoiseSignals.Any(s => titleLower.Contains(s, StringComparison.OrdinalIgnoreCase));
        bool hasDirectClientNeed = combinedLower.Contains("freelance") || combinedLower.Contains("part-time") ||
                                   combinedLower.Contains("part time") || combinedLower.Contains("b2b") ||
                                   combinedLower.Contains("direct client") || combinedLower.Contains("contract");

        // 1. Tech relevance (0..25)
        var matchedTech = new List<string>();
        var techPoints = 0;
        foreach (var (kw, display, weight) in TechSignals)
        {
            var matched = kw is "c#" or ".net" or ".net 8" or "asp.net" or "asp.net core"
                ? Regex.IsMatch(combinedLower, $@"(?:^|[^a-z0-9]){Regex.Escape(kw)}(?:$|[^a-z0-9])", RegexOptions.IgnoreCase)
                : Regex.IsMatch(combinedLower, $@"\b{Regex.Escape(kw)}\b", RegexOptions.IgnoreCase);

            if (matched)
            {
                // Avoid redundant generic parent tags when a more specific tag is already matched
                if (display == "ASP.NET" && matchedTech.Contains("ASP.NET Core", StringComparer.OrdinalIgnoreCase)) continue;
                if (display == ".NET" && (matchedTech.Contains(".NET 8", StringComparer.OrdinalIgnoreCase) || matchedTech.Contains("ASP.NET Core", StringComparer.OrdinalIgnoreCase))) continue;

                if (!matchedTech.Contains(display, StringComparer.OrdinalIgnoreCase))
                {
                    matchedTech.Add(display);
                    techPoints += weight;
                }
            }
        }
        int relevanceScore = Math.Clamp(techPoints, 0, 25);

        // 2. Evidence of software development requirements (0..25)
        int reqHits = RequirementSignals.Count(s => combinedLower.Contains(s, StringComparison.OrdinalIgnoreCase));
        int requirementsScore = reqHits switch
        {
            0 => 0,
            1 => 8,
            2 => 14,
            3 => 19,
            _ => 25
        };
        if (rawText.Length >= 80 && matchedTech.Count > 0 && requirementsScore < 10)
        {
            requirementsScore += 5;
        }
        requirementsScore = Math.Clamp(requirementsScore, 0, 25);

        // 3. Part-time / contract / remote collaboration fit (0..15)
        int collabHits = CollaborationSignals.Count(s => combinedLower.Contains(s, StringComparison.OrdinalIgnoreCase));
        bool fullTimeOnly = FullTimeOnlySignals.Any(s => combinedLower.Contains(s, StringComparison.OrdinalIgnoreCase));
        int collabScore = fullTimeOnly ? 2 : Math.Clamp(collabHits * 5, 0, 15);
        if (!fullTimeOnly && collabHits == 0 && (combinedLower.Contains("agency") || combinedLower.Contains("startup") || combinedLower.Contains("founder")))
        {
            collabScore = 6; // Agencies & startups often stay open to part-time specialists
        }

        // 4. Company size & business relevance (0..15)
        int companyHits = CompanyTypeSignals.Count(s => combinedLower.Contains(s, StringComparison.OrdinalIgnoreCase));
        int companyScore = companyHits > 0
            ? Math.Clamp(7 + companyHits * 3, 0, 15)
            : (companyName != Lead.NotVerified ? 5 : 2);

        // 5. Decision-maker accessibility (0..10)
        bool isDecisionMaker = DecisionMakerTitles.Any(t => titleLower.Contains(t, StringComparison.OrdinalIgnoreCase));
        int decisionMakerScore = isDecisionMaker
            ? 10
            : (jobTitle == Lead.NotVerified ? 3 : (isRecruiter ? 1 : 5));

        // 6. Recency of LinkedIn activity (0..10)
        int recencyScore = 4; // Neutral when date is unverified
        if (c.ActivityDateUtc.HasValue)
        {
            var ageDays = (DateTimeOffset.UtcNow - c.ActivityDateUtc.Value).TotalDays;
            recencyScore = ageDays switch
            {
                <= 3 => 10,
                <= 7 => 9,
                <= 14 => 7,
                <= 30 => 5,
                <= 60 => 3,
                _ => 1
            };
        }

        int totalOutOf100 = relevanceScore + requirementsScore + collabScore + companyScore + decisionMakerScore + recencyScore;
        int leadScore = totalOutOf100 == 0 ? 1 : Math.Clamp((int)Math.Round(totalOutOf100 / 10.0, MidpointRounding.AwayFromZero), 1, 10);

        // Determine qualification strictly
        string? rejectionReason = null;
        if (isRecruiter && !hasDirectClientNeed)
        {
            rejectionReason = "Excluded: recruiter profile without direct client-side freelance/contract requirement.";
        }
        else if (matchedTech.Count == 0 && requirementsScore == 0 && !isDecisionMaker && string.IsNullOrWhiteSpace(rawText))
        {
            rejectionReason = "Excluded: insufficient verifiable development-related signals. Paste LinkedIn post/profile context to evaluate.";
        }
        else if (matchedTech.Count == 0 && rawText.Length > 0 && requirementsScore < 10)
        {
            rejectionReason = "Excluded: no verifiable .NET, Full Stack, React, Angular, Azure, or software development signals found.";
        }
        else if (leadScore < minimumScore)
        {
            rejectionReason = $"Excluded: score {leadScore}/10 is below minimum qualification threshold ({minimumScore}/10).";
        }

        var techSummary = matchedTech.Count > 0 ? string.Join(", ", matchedTech) : Lead.NotVerified;
        var evidence = BuildEvidence(rawText, matchedTech, reqHits, collabHits, isDecisionMaker, input.Candidate.UrlType);

        var (connDraft, followUpDraft, nextAction) = BuildDrafts(
            personName, jobTitle, companyName, matchedTech, collabHits > 0, fullTimeOnly, leadScore, input.CanonicalPostUrl);

        var explanation =
            $"Tech {relevanceScore}/25 | Requirements {requirementsScore}/25 | Collab Fit {collabScore}/15 | " +
            $"Company {companyScore}/15 | Decision Maker {decisionMakerScore}/10 | Recency {recencyScore}/10 " +
            $"= {totalOutOf100}/100 ({leadScore}/10).";

        return new QualificationAnalysisResult(
            IsQualified: rejectionReason == null,
            RejectionReason: rejectionReason,
            PersonName: personName,
            JobTitle: jobTitle,
            CompanyName: companyName,
            Country: country,
            Evidence: evidence,
            TechnologyRequirements: techSummary,
            RelevanceScore: relevanceScore,
            RequirementsEvidenceScore: requirementsScore,
            CollaborationFitScore: collabScore,
            CompanyRelevanceScore: companyScore,
            DecisionMakerScore: decisionMakerScore,
            ActivityRecencyScore: recencyScore,
            LeadScore: leadScore,
            ScoreExplanation: explanation,
            ConnectionRequestDraft: connDraft,
            FollowUpMessageDraft: followUpDraft,
            RecommendedNextAction: nextAction,
            GeneratorUsed: "LocalHeuristic");
    }

    public static (string ConnectionRequest, string FollowUpMessage, string RecommendedNextAction) BuildDrafts(
        string personName,
        string jobTitle,
        string companyName,
        IReadOnlyList<string> matchedTech,
        bool hasCollabSignal,
        bool fullTimeOnly,
        int leadScore,
        string canonicalPostUrl)
    {
        var firstName = personName != Lead.NotVerified
            ? personName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "there"
            : "there";

        var greeting = firstName != "there" ? $"Hi {firstName}" : "Hi";
        var techPhrase = matchedTech.Count switch
        {
            0 => ".NET 8, React/Angular, and Azure",
            1 => matchedTech[0],
            2 => $"{matchedTech[0]} & {matchedTech[1]}",
            _ => $"{matchedTech[0]}, {matchedTech[1]} & {matchedTech[2]}"
        };

        var companyRef = companyName != Lead.NotVerified ? $" at {companyName}" : string.Empty;
        var postRef = canonicalPostUrl != Lead.NotVerified ? "your recent LinkedIn post" : "your work";

        var connMessage = hasCollabSignal
            ? $"{greeting}, saw {postRef} around {techPhrase}. I'm a Senior Full Stack .NET dev (9+ yrs) helping teams part-time/remotely with ASP.NET Core, React/Angular & Azure. Would love to connect!"
            : $"{greeting}, came across {postRef}{companyRef}. I'm a Senior Full Stack .NET engineer (9+ yrs: C#, .NET 8, React/Angular, Azure) and enjoy connecting with tech leaders. Open to connecting?";

        connMessage = LinkedInUrlValidator.EnforceConnectionRequestLimit(connMessage);

        var companyDisplay = companyName != Lead.NotVerified ? companyName : "your team";
        var collabLine = fullTimeOnly
            ? "I understand you may be prioritizing full-time hires, though if you ever need temporary part-time capacity during peak sprints or migrations, I'd be happy to help."
            : "I'm currently available for part-time, remote freelance collaboration — ideal for feature delivery, API integrations, legacy modernization, or SQL Server/Azure performance tuning without full-time overhead.";

        var followUp =
            $"{greeting},\n\n" +
            $"Thanks for connecting! I noticed {postRef}{(matchedTech.Count > 0 ? $" involving {techPhrase}" : "")} and wanted to briefly share how I might support {companyDisplay}.\n\n" +
            $"With 9+ years as a Senior / Lead Full Stack .NET Developer, I work across:\n" +
            $"• Backend: C#, .NET 8, ASP.NET Core, Web API, Microservices (Clean Architecture, CQRS, Event-Driven)\n" +
            $"• Frontend: React, Angular, TypeScript\n" +
            $"• Data & Cloud: SQL Server, PostgreSQL, MongoDB, Redis & Microsoft Azure\n\n" +
            $"{collabLine}\n\n" +
            $"Would you be open to a quick 15-minute chat next week to see if there's a fit? No pressure at all.\n\n" +
            $"Best regards";

        var nextAction = leadScore >= 8
            ? "High-priority lead: verify profile/post manually on LinkedIn, approve draft, then send personalized connection request."
            : leadScore >= 6
                ? "Good fit: review evidence and post context, refine draft if needed, and manually connect on LinkedIn."
                : "Moderate fit: verify whether company has active .NET/Full Stack needs before sending a connection request.";

        return (connMessage, followUp, nextAction);
    }

    private static string BuildEvidence(
        string rawText,
        IReadOnlyList<string> matchedTech,
        int reqHits,
        int collabHits,
        bool isDecisionMaker,
        Domain.Enums.LinkedInUrlType urlType)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return isDecisionMaker
                ? $"Verifiable LinkedIn {urlType.ToString().ToLowerInvariant()} for a decision-maker; paste post/about text to extract specific project requirements."
                : $"Verifiable LinkedIn {urlType.ToString().ToLowerInvariant()} link saved. Add post or profile text to verify technical needs.";
        }

        var snippet = rawText.Length > 260 ? rawText[..257].Trim() + "…" : rawText;
        var reasons = new List<string>();
        if (matchedTech.Count > 0) reasons.Add($"Mentions {string.Join(", ", matchedTech.Take(5))}");
        if (reqHits > 0) reasons.Add("contains active software requirement/hiring language");
        if (collabHits > 0) reasons.Add("signals openness to part-time/contract/remote collaboration");
        if (isDecisionMaker) reasons.Add("decision-maker role");

        var prefix = reasons.Count > 0 ? char.ToUpper(reasons[0][0]) + reasons[0][1..] + (reasons.Count > 1 ? "; " + string.Join("; ", reasons.Skip(1)) : "") + ". " : "";
        return $"{prefix}Snippet: \"{snippet}\"";
    }

    private static string CleanOrNotVerified(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Lead.NotVerified : value.Trim();

    private static string NormalizeCountry(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "us" or "usa" or "united states" => "USA",
        "uk" or "united kingdom" => "United Kingdom",
        "uae" or "united arab emirates" or "dubai" => "UAE",
        _ => raw.Trim()
    };
}
