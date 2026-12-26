using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace LeadPilot.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LeadsController : ControllerBase
{
    private readonly ILeadService _leadService;
    private readonly ILeadExportService _exportService;

    public LeadsController(ILeadService leadService, ILeadExportService exportService)
    {
        _leadService = leadService;
        _exportService = exportService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<LeadDto>>> GetLeads(
        [FromQuery] string? search,
        [FromQuery] string? country,
        [FromQuery] string? company,
        [FromQuery] string? jobTitle,
        [FromQuery] int? minScore,
        [FromQuery] int? maxScore,
        [FromQuery] LeadStatus? status,
        [FromQuery] bool? onlyHighQuality,
        [FromQuery] bool? excludeRejected,
        [FromQuery] string sortBy = "score",
        [FromQuery] bool sortDesc = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var filter = new LeadFilterRequest(
            search, country, company, jobTitle, minScore, maxScore,
            status, onlyHighQuality, excludeRejected, sortBy, sortDesc, page, pageSize);

        return Ok(await _leadService.GetLeadsAsync(filter, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LeadDto>> GetById(Guid id, CancellationToken ct)
    {
        var lead = await _leadService.GetLeadByIdAsync(id, ct);
        return lead is null ? NotFound() : Ok(lead);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<LeadDto>> UpdateStatus(Guid id, [FromBody] UpdateLeadStatusRequest request, CancellationToken ct)
    {
        var lead = await _leadService.UpdateStatusAsync(id, request, ct);
        return lead is null ? NotFound() : Ok(lead);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LeadDto>> UpdateLead(Guid id, [FromBody] UpdateLeadDraftsRequest request, CancellationToken ct)
    {
        try
        {
            var lead = await _leadService.UpdateLeadAsync(id, request, ct);
            return lead is null ? NotFound() : Ok(lead);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/regenerate-drafts")]
    public async Task<ActionResult<LeadDto>> RegenerateDrafts(Guid id, CancellationToken ct)
    {
        var lead = await _leadService.RegenerateDraftsAsync(id, ct);
        return lead is null ? NotFound() : Ok(lead);
    }

    [HttpPost("{id:guid}/rediscover")]
    public async Task<IActionResult> FlagForRediscovery(Guid id, CancellationToken ct)
    {
        var ok = await _leadService.FlagForRediscoveryAsync(id, ct);
        return ok ? Ok(new { flagged = true }) : NotFound();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var ok = await _leadService.DeleteLeadAsync(id, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string format = "csv",
        [FromQuery] string? search = null,
        [FromQuery] string? country = null,
        [FromQuery] string? company = null,
        [FromQuery] string? jobTitle = null,
        [FromQuery] int? minScore = null,
        [FromQuery] LeadStatus? status = null,
        CancellationToken ct = default)
    {
        var paged = await _leadService.GetLeadsAsync(
            new LeadFilterRequest(search, country, company, jobTitle, minScore, null, status, null, null, "score", true, 1, 500),
            ct);

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmm");
        if (format.Equals("xlsx", StringComparison.OrdinalIgnoreCase) || format.Equals("excel", StringComparison.OrdinalIgnoreCase))
        {
            var bytes = _exportService.ExportToExcel(paged.Items);
            return File(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"leadpilot-linkedin-leads-{stamp}.xlsx");
        }

        var csvBytes = _exportService.ExportToCsv(paged.Items);
        return File(csvBytes, "text/csv; charset=utf-8", $"leadpilot-linkedin-leads-{stamp}.csv");
    }
}
