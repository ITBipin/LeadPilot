using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using LeadPilot.Domain.Entities;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;
using LeadPilot.Infrastructure.Persistence;
using LeadPilot.Infrastructure.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LeadPilot.Tests;

public class LeadPilotTests
{
    [Theory]
    [InlineData("https://www.linkedin.com/in/john-doe-dotnet/?trk=abc", LinkedInUrlType.Profile, "https://www.linkedin.com/in/john-doe-dotnet")]
    [InlineData("https://uk.linkedin.com/in/jane-smith-cto", LinkedInUrlType.Profile, "https://www.linkedin.com/in/jane-smith-cto")]
    [InlineData("https://linkedin.com/company/acme-saas-ltd/", LinkedInUrlType.Company, "https://www.linkedin.com/company/acme-saas-ltd")]
    [InlineData("https://www.linkedin.com/posts/acme_dotnet-azure-contract-activity-1234567890?utm_source=share", LinkedInUrlType.Post, "https://www.linkedin.com/posts/acme_dotnet-azure-contract-activity-1234567890")]
    [InlineData("https://www.linkedin.com/feed/update/urn:li:activity:9876543210/", LinkedInUrlType.Post, "https://www.linkedin.com/feed/update/urn:li:activity:9876543210")]
    [InlineData("www.linkedin.com/in/clean-arch-dev", LinkedInUrlType.Profile, "https://www.linkedin.com/in/clean-arch-dev")]
    public void LinkedInUrlValidator_Accepts_Valid_LinkedIn_Urls(string input, LinkedInUrlType expectedType, string expectedCanonical)
    {
        var res = LinkedInUrlValidator.Validate(input);
        Assert.True(res.IsValid);
        Assert.Equal(expectedType, res.UrlType);
        Assert.Equal(expectedCanonical, res.CanonicalUrl);
    }

    [Theory]
    [InlineData("https://www.upwork.com/jobs/dotnet-developer")]
    [InlineData("https://www.fiverr.com/categories/programming-tech")]
    [InlineData("https://www.freelancer.com/projects/asp-net")]
    [InlineData("https://www.indeed.com/viewjob?jk=123")]
    [InlineData("https://www.naukri.com/dotnet-jobs")]
    [InlineData("https://www.glassdoor.com/Job/index.htm")]
    [InlineData("https://wellfound.com/jobs")]
    [InlineData("https://www.google.com/search?q=dotnet+contract")]
    [InlineData("https://linkedin.com.evil.com/in/spoofed")]
    [InlineData("https://www.linkedin.com/redir/redirect?url=https://evil.com")]
    [InlineData("https://www.linkedin.com/")]
    [InlineData("")]
    public void LinkedInUrlValidator_Rejects_Non_LinkedIn_And_Invalid_Urls(string input)
    {
        var res = LinkedInUrlValidator.Validate(input);
        Assert.False(res.IsValid);
        Assert.Equal(LinkedInUrlType.Invalid, res.UrlType);
    }

    [Fact]
    public void ConnectionRequest_Never_Exceeds_300_Characters()
    {
        var longText = string.Join(' ', Enumerable.Repeat("Experienced Senior Full Stack .NET 8 and React developer ready to collaborate remotely.", 10));
        var enforced = LinkedInUrlValidator.EnforceConnectionRequestLimit(longText);
        Assert.True(enforced.Length <= Lead.MaxConnectionRequestLength);
    }

    [Fact]
    public void LocalAnalyzer_Qualifies_Strong_DotNet_PartTime_Lead()
    {
        var input = new LeadQualificationInput(
            new RawLinkedInCandidate(
                SourceUrl: "https://www.linkedin.com/posts/sample_dotnet-activity-1",
                UrlType: LinkedInUrlType.Post,
                PersonName: "Alex Rivera",
                JobTitle: "Founder & CTO",
                CompanyName: "CloudPulse SaaS",
                Country: "UK",
                LinkedInProfileUrl: "https://www.linkedin.com/in/alex-rivera-test",
                LinkedInCompanyUrl: "https://www.linkedin.com/company/cloudpulse-saas",
                LinkedInPostUrl: "https://www.linkedin.com/posts/sample_dotnet-activity-1",
                RawContent: "Looking for a part-time freelance Senior C# .NET 8 and ASP.NET Core developer with React and Microsoft Azure experience to help with legacy modernization and SQL Server optimization. Remote B2B contract.",
                ActivityDateUtc: DateTimeOffset.UtcNow.AddDays(-2),
                SourceType: DiscoverySourceType.ManualIntake),
            CanonicalProfileUrl: "https://www.linkedin.com/in/alex-rivera-test",
            CanonicalCompanyUrl: "https://www.linkedin.com/company/cloudpulse-saas",
            CanonicalPostUrl: "https://www.linkedin.com/posts/sample_dotnet-activity-1");

        var result = LocalHeuristicLeadAnalyzer.Analyze(input, minimumScore: 4);

        Assert.True(result.IsQualified);
        Assert.InRange(result.LeadScore, 8, 10);
        Assert.Contains(".NET 8", result.TechnologyRequirements);
        Assert.Contains("React", result.TechnologyRequirements);
        Assert.Contains("Microsoft Azure", result.TechnologyRequirements);
        Assert.True(result.ConnectionRequestDraft.Length <= 300);
        Assert.Contains("part-time", result.FollowUpMessageDraft, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LocalAnalyzer_Excludes_Recruiter_Without_Client_Freelance_Need()
    {
        var input = new LeadQualificationInput(
            new RawLinkedInCandidate(
                SourceUrl: "https://www.linkedin.com/in/recruiter-example",
                UrlType: LinkedInUrlType.Profile,
                PersonName: "Sam Recruiter",
                JobTitle: "Senior Technical Recruiter",
                CompanyName: "Staffing Hub",
                Country: "USA",
                LinkedInProfileUrl: "https://www.linkedin.com/in/recruiter-example",
                LinkedInCompanyUrl: null,
                LinkedInPostUrl: null,
                RawContent: "We are hiring for our client full-time only on-site 5 days in office.",
                ActivityDateUtc: DateTimeOffset.UtcNow.AddDays(-3),
                SourceType: DiscoverySourceType.ManualIntake),
            CanonicalProfileUrl: "https://www.linkedin.com/in/recruiter-example",
            CanonicalCompanyUrl: Lead.NotVerified,
            CanonicalPostUrl: Lead.NotVerified);

        var result = LocalHeuristicLeadAnalyzer.Analyze(input, minimumScore: 4);
        Assert.False(result.IsQualified);
        Assert.Contains("recruiter", result.RejectionReason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LocalAnalyzer_Marks_Missing_Fields_As_NotVerified()
    {
        var input = new LeadQualificationInput(
            new RawLinkedInCandidate(
                SourceUrl: "https://www.linkedin.com/posts/unknown-post-123",
                UrlType: LinkedInUrlType.Post,
                PersonName: null,
                JobTitle: null,
                CompanyName: null,
                Country: null,
                LinkedInProfileUrl: null,
                LinkedInCompanyUrl: null,
                LinkedInPostUrl: "https://www.linkedin.com/posts/unknown-post-123",
                RawContent: "Need freelance ASP.NET Core Web API developer for API integration project.",
                ActivityDateUtc: null,
                SourceType: DiscoverySourceType.ManualIntake),
            CanonicalProfileUrl: Lead.NotVerified,
            CanonicalCompanyUrl: Lead.NotVerified,
            CanonicalPostUrl: "https://www.linkedin.com/posts/unknown-post-123");

        var result = LocalHeuristicLeadAnalyzer.Analyze(input, minimumScore: 4);
        Assert.True(result.IsQualified);
        Assert.Equal(Lead.NotVerified, result.PersonName);
        Assert.Equal(Lead.NotVerified, result.JobTitle);
        Assert.Equal(Lead.NotVerified, result.CompanyName);
        Assert.Equal(Lead.NotVerified, result.Country);
    }

    [Fact]
    public void IstScheduleHelper_Returns_Exact_Daily_Slots()
    {
        // 01:00 UTC == 06:30 IST -> next slot should be 08:00 IST (02:30 UTC)
        var t1 = new DateTimeOffset(2026, 12, 27, 1, 0, 0, TimeSpan.Zero);
        var (next1, label1) = IstScheduleHelper.GetNextSlot(t1);
        Assert.Equal("08:00 IST", label1);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 2, 30, 0, TimeSpan.Zero), next1);

        // 03:00 UTC == 08:30 IST -> next slot should be 13:30 IST (08:00 UTC)
        var t2 = new DateTimeOffset(2026, 12, 27, 3, 0, 0, TimeSpan.Zero);
        var (next2, label2) = IstScheduleHelper.GetNextSlot(t2);
        Assert.Equal("13:30 IST", label2);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 8, 0, 0, TimeSpan.Zero), next2);

        // 09:00 UTC == 14:30 IST -> next slot should be 18:00 IST (12:30 UTC)
        var t3 = new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
        var (next3, label3) = IstScheduleHelper.GetNextSlot(t3);
        Assert.Equal("18:00 IST", label3);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 12, 30, 0, TimeSpan.Zero), next3);

        // 13:00 UTC == 18:30 IST -> next slot should be tomorrow 08:00 IST (02:30 UTC)
        var t4 = new DateTimeOffset(2026, 12, 27, 13, 0, 0, TimeSpan.Zero);
        var (next4, label4) = IstScheduleHelper.GetNextSlot(t4);
        Assert.Equal("08:00 IST", label4);
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 2, 30, 0, TimeSpan.Zero), next4);
    }

    [Fact]
    public async Task DiscoveryOrchestrator_Prevents_Duplicates_And_Rejects_External_Urls()
    {
        var options = new DbContextOptionsBuilder<LeadPilotDbContext>()
            .UseInMemoryDatabase($"leadpilot-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new LeadPilotDbContext(options);
        var dp = DataProtectionProvider.Create("LeadPilotTest");
        var cfg = new ConfigurationBuilder().Build();
        var settings = new SettingsStore(db, dp, cfg);
        var qualifier = new LeadQualificationService(settings, []);
        var orchestrator = new DiscoveryOrchestrator(db, qualifier, settings, [], NullLogger<DiscoveryOrchestrator>.Instance);

        var batch = new BulkIntakeRequest(
        [
            new IntakeLeadRequest(
                LinkedInUrl: "https://www.upwork.com/jobs/fake",
                RawContent: "Looking for .NET developer"),
            new IntakeLeadRequest(
                LinkedInUrl: "https://www.linkedin.com/in/founder-one",
                PersonName: "Taylor One",
                JobTitle: "Founder",
                CompanyName: "Alpha Tech Solutions",
                Country: "USA",
                RawContent: "Seeking part-time .NET 8 and Angular contractor for API integration."),
            new IntakeLeadRequest(
                LinkedInUrl: "https://www.linkedin.com/in/founder-one/?trk=dup",
                PersonName: "Taylor One",
                JobTitle: "Founder",
                CompanyName: "Alpha Tech Solutions",
                Country: "USA",
                RawContent: "Seeking part-time .NET 8 and Angular contractor for API integration."),
            new IntakeLeadRequest(
                LinkedInUrl: "https://www.linkedin.com/in/cto-two",
                PersonName: "Morgan Two",
                JobTitle: "CTO",
                CompanyName: "Alpha Tech Ltd",
                Country: "USA",
                RawContent: "Need freelance ASP.NET Core Web API and Azure microservices consultant.")
        ], ProcessImmediately: true);

        var results = await orchestrator.IntakeAsync(batch);

        Assert.False(results[0].Accepted); // Upwork rejected
        Assert.True(results[1].IsQualified); // First founder qualified
        Assert.True(results[2].IsDuplicate); // Canonical profile dup prevented
        Assert.True(results[3].IsQualified); // Different person at same normalized company allowed but flagged
        Assert.True(results[3].Lead!.IsDuplicateCompany);

        Assert.Equal(2, await db.Leads.CountAsync());
    }

    [Fact]
    public void ExportService_Produces_Csv_And_Excel_And_Neutralizes_Formulas()
    {
        var export = new LeadExportService();
        var sample = new LeadDto(
            Guid.NewGuid(),
            "=CMD|' /C calc'!A0",
            "CTO",
            "TestCorp",
            "UK",
            "https://www.linkedin.com/in/test",
            Lead.NotVerified,
            Lead.NotVerified,
            "Mentions .NET 8",
            ".NET 8, React",
            9,
            "Hi, would love to connect.",
            26,
            "Hello, I can help part-time.",
            "Approve and connect",
            new LeadScoreBreakdownDto(25, 25, 15, 10, 10, 5, 90, "Test"),
            LeadStatus.NewLead,
            "New Lead",
            DiscoverySourceType.ManualIntake,
            "LocalHeuristic",
            null,
            null,
            null,
            null,
            false,
            false,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            null,
            null,
            []);

        var csv = export.ExportToCsv([sample]);
        var csvText = System.Text.Encoding.UTF8.GetString(csv);
        Assert.Contains("\"'=CMD", csvText); // Neutralized formula injection

        var xlsx = export.ExportToExcel([sample]);
        Assert.True(xlsx.Length > 1000);
        Assert.Equal((byte)'P', xlsx[0]); // ZIP/XLSX magic header PK
        Assert.Equal((byte)'K', xlsx[1]);
    }
}
