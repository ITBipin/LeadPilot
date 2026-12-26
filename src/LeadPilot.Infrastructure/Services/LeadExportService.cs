using System.Text;
using ClosedXML.Excel;
using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;

namespace LeadPilot.Infrastructure.Services;

public class LeadExportService : ILeadExportService
{
    private static readonly string[] Headers =
    [
        "Person Name",
        "Job Title",
        "Company Name",
        "Country",
        "Lead Score (/10)",
        "Status",
        "LinkedIn Profile URL",
        "LinkedIn Company URL",
        "LinkedIn Post URL",
        "Technology Requirements",
        "Evidence",
        "Connection Request Draft (<=300 chars)",
        "Follow-up Message Draft",
        "Recommended Next Action",
        "Score Breakdown",
        "Duplicate Company",
        "Discovered At (UTC)"
    ];

    public byte[] ExportToCsv(IReadOnlyList<LeadDto> leads)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Headers.Select(EscapeCsv)));

        foreach (var l in leads)
        {
            var row = new[]
            {
                l.PersonName,
                l.JobTitle,
                l.CompanyName,
                l.Country,
                l.LeadScore.ToString(),
                l.StatusLabel,
                l.LinkedInProfileUrl,
                l.LinkedInCompanyUrl,
                l.LinkedInPostUrl,
                l.TechnologyRequirements,
                l.Evidence,
                l.ConnectionRequestDraft,
                l.FollowUpMessageDraft,
                l.RecommendedNextAction,
                l.ScoreBreakdown.Explanation,
                l.IsDuplicateCompany ? "Yes" : "No",
                l.DiscoveredAtUtc.ToString("yyyy-MM-dd HH:mm:ss")
            };
            sb.AppendLine(string.Join(",", row.Select(EscapeCsv)));
        }

        // UTF-8 with BOM for clean opening in Microsoft Excel on Windows
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public byte[] ExportToExcel(IReadOnlyList<LeadDto> leads)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("LinkedIn Leads");

        for (var col = 0; col < Headers.Length; col++)
        {
            var cell = ws.Cell(1, col + 1);
            cell.Value = Headers[col];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0A66C2");
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        for (var i = 0; i < leads.Count; i++)
        {
            var l = leads[i];
            var row = i + 2;
            ws.Cell(row, 1).Value = l.PersonName;
            ws.Cell(row, 2).Value = l.JobTitle;
            ws.Cell(row, 3).Value = l.CompanyName;
            ws.Cell(row, 4).Value = l.Country;
            ws.Cell(row, 5).Value = l.LeadScore;
            ws.Cell(row, 6).Value = l.StatusLabel;
            ws.Cell(row, 7).Value = l.LinkedInProfileUrl;
            ws.Cell(row, 8).Value = l.LinkedInCompanyUrl;
            ws.Cell(row, 9).Value = l.LinkedInPostUrl;
            ws.Cell(row, 10).Value = l.TechnologyRequirements;
            ws.Cell(row, 11).Value = l.Evidence;
            ws.Cell(row, 12).Value = l.ConnectionRequestDraft;
            ws.Cell(row, 13).Value = l.FollowUpMessageDraft;
            ws.Cell(row, 14).Value = l.RecommendedNextAction;
            ws.Cell(row, 15).Value = l.ScoreBreakdown.Explanation;
            ws.Cell(row, 16).Value = l.IsDuplicateCompany ? "Yes" : "No";
            ws.Cell(row, 17).Value = l.DiscoveredAtUtc.ToString("yyyy-MM-dd HH:mm:ss");

            if (l.LeadScore >= 8)
            {
                ws.Cell(row, 5).Style.Fill.BackgroundColor = XLColor.FromHtml("#DCFCE7");
                ws.Cell(row, 5).Style.Font.FontColor = XLColor.FromHtml("#166534");
                ws.Cell(row, 5).Style.Font.Bold = true;
            }
        }

        ws.Range(1, 1, Math.Max(1, leads.Count + 1), Headers.Length).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents(1, Math.Min(leads.Count + 1, 50), 12, 48);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        // Neutralize spreadsheet formula injection (=, +, -, @) on user/external content
        var sanitized = value;
        if (sanitized[0] is '=' or '+' or '-' or '@')
        {
            sanitized = "'" + sanitized;
        }
        return $"\"{sanitized.Replace("\"", "\"\"")}\"";
    }
}
