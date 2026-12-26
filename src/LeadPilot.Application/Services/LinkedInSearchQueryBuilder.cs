using LeadPilot.Application.DTOs;

namespace LeadPilot.Application.Services;

/// <summary>
/// Generates strictly LinkedIn-only search URLs (linkedin.com/search/results/...)
/// so the user can manually browse genuine LinkedIn posts/people/companies in their own browser
/// without any scraping, automation, or non-LinkedIn platforms.
/// </summary>
public static class LinkedInSearchQueryBuilder
{
    public static IReadOnlyList<LinkedInSearchTemplateDto> GetTemplates()
    {
        var items = new List<(string Id, string Title, string Category, string Desc, string Query, string Type)>
        {
            (
                "posts-dotnet-freelance",
                "Freelance / Contract .NET Posts",
                "Posts (Highest Intent)",
                "Recent LinkedIn posts asking for freelance, contract, or part-time C# / .NET / ASP.NET Core developers.",
                "(\".NET\" OR \"ASP.NET Core\" OR \"C#\") (\"freelance\" OR \"contract\" OR \"part-time\")",
                "content"
            ),
            (
                "posts-fullstack-react-angular",
                "Full Stack .NET + React/Angular Needs",
                "Posts (Highest Intent)",
                "Founders and agencies looking for Full Stack .NET developers with React, Angular, or TypeScript.",
                "(\".NET\" OR \"ASP.NET\") (\"React\" OR \"Angular\") (\"looking for\" OR \"need\" OR \"contractor\")",
                "content"
            ),
            (
                "posts-azure-microservices",
                "Azure, Microservices & API Modernization",
                "Posts (Architecture)",
                "Posts about legacy .NET modernization, Azure migration, Web API integrations, or microservices help.",
                "(\"legacy modernization\" OR \"Azure\" OR \"microservices\" OR \"API integration\") \".NET\"",
                "content"
            ),
            (
                "posts-sql-optimization",
                "SQL Server & Performance Tuning",
                "Posts (Maintenance)",
                "Companies asking for help with SQL Server optimization, bug fixes, or ongoing .NET maintenance.",
                "(\"SQL Server\" OR \"bug fix\" OR \"maintenance\" OR \"performance\") (\".NET\" OR \"C#\")",
                "content"
            ),
            (
                "people-agency-owners",
                "Software Agency Owners (.NET)",
                "Decision Makers",
                "Agency owners & founders who regularly bring on part-time senior .NET contractors for client delivery.",
                "(\"Agency Owner\" OR \"Founder\") (\".NET\" OR \"ASP.NET\" OR \"Microsoft Azure\")",
                "people"
            ),
            (
                "people-ctos-saas",
                "SaaS CTOs & Engineering Managers",
                "Decision Makers",
                "CTOs, Technical Directors, and Engineering Managers building .NET + React/Angular SaaS platforms.",
                "(\"CTO\" OR \"Technical Director\" OR \"Engineering Manager\") (\"ASP.NET Core\" OR \".NET 8\" OR \"Azure\")",
                "people"
            ),
            (
                "companies-dotnet-consulting",
                ".NET Consulting & Digital Product Companies",
                "Companies",
                "IT consulting firms and SMB technology companies delivering C# / Azure / React solutions.",
                "\"ASP.NET Core\" OR \".NET\" \"consulting\" OR \"software agency\"",
                "companies"
            ),
            (
                "posts-uk-us-uae-sg",
                "Global Markets (US/UK/CA/UAE/AU/SG)",
                "Worldwide Posts",
                "Remote .NET freelance and B2B contract opportunities targeting international time zones.",
                "(\".NET\" OR \"C#\") (\"remote\" OR \"B2B\" OR \"outside IR35\" OR \"C2C\") (\"contract\" OR \"freelance\")",
                "content"
            )
        };

        return items.Select(i => new LinkedInSearchTemplateDto(
            Id: i.Id,
            Title: i.Title,
            Category: i.Category,
            Description: i.Desc,
            QueryText: i.Query,
            LinkedInSearchUrl: BuildLinkedInSearchUrl(i.Query, i.Type),
            SearchType: i.Type)).ToList();
    }

    public static string BuildLinkedInSearchUrl(string query, string searchType)
    {
        var encoded = Uri.EscapeDataString(query);
        return searchType.ToLowerInvariant() switch
        {
            "people" => $"https://www.linkedin.com/search/results/people/?keywords={encoded}",
            "companies" => $"https://www.linkedin.com/search/results/companies/?keywords={encoded}",
            _ => $"https://www.linkedin.com/search/results/content/?keywords={encoded}&sortBy=%22date_posted%22"
        };
    }
}
