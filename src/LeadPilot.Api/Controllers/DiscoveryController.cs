using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using LeadPilot.Domain.Enums;
using LeadPilot.Domain.Validation;
using Microsoft.AspNetCore.Mvc;

namespace LeadPilot.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DiscoveryController : ControllerBase
{
    private readonly IDiscoveryOrchestrator _orchestrator;
    private readonly ILeadService _leadService;

    public DiscoveryController(IDiscoveryOrchestrator orchestrator, ILeadService leadService)
    {
        _orchestrator = orchestrator;
        _leadService = leadService;
    }

    [HttpPost("intake")]
    public async Task<ActionResult<IntakeItemResultDto>> IntakeSingle([FromBody] IntakeLeadRequest request, CancellationToken ct)
    {
        var results = await _orchestrator.IntakeAsync(new BulkIntakeRequest([request], request.ProcessImmediately), ct);
        var single = results.FirstOrDefault();
        if (single is null) return BadRequest(new { error = "Empty request." });
        return single.Accepted ? Ok(single) : BadRequest(single);
    }

    [HttpPost("intake/bulk")]
    public async Task<ActionResult<IReadOnlyList<IntakeItemResultDto>>> IntakeBulk([FromBody] BulkIntakeRequest request, CancellationToken ct)
    {
        if (request.Items is null || request.Items.Count == 0)
            return BadRequest(new { error = "Provide at least one LinkedIn item." });

        var results = await _orchestrator.IntakeAsync(request, ct);
        return Ok(results);
    }

    [HttpPost("run")]
    public async Task<ActionResult<DiscoveryRunDto>> TriggerManualRun(CancellationToken ct)
    {
        var run = await _orchestrator.RunDiscoveryAsync("Manual", "Manual", true, ct);
        return Ok(run);
    }

    [HttpGet("queue")]
    public async Task<ActionResult<IReadOnlyList<DiscoveryQueueItemDto>>> GetQueue(
        [FromQuery] QueueItemStatus? status = null,
        CancellationToken ct = default)
    {
        return Ok(await _leadService.GetQueueItemsAsync(status, ct));
    }

    [HttpDelete("queue/{id:guid}")]
    public async Task<IActionResult> DeleteQueueItem(Guid id, CancellationToken ct)
    {
        var ok = await _leadService.DeleteQueueItemAsync(id, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpGet("runs")]
    public async Task<ActionResult<IReadOnlyList<DiscoveryRunDto>>> GetRuns([FromQuery] int take = 20, CancellationToken ct = default)
    {
        return Ok(await _leadService.GetRecentRunsAsync(take, ct));
    }

    [HttpGet("search-templates")]
    public ActionResult<IReadOnlyList<LinkedInSearchTemplateDto>> GetSearchTemplates()
    {
        return Ok(LinkedInSearchQueryBuilder.GetTemplates());
    }

    [HttpPost("validate-url")]
    public IActionResult ValidateUrl([FromBody] ValidateUrlRequest request)
    {
        var result = LinkedInUrlValidator.Validate(request.Url);
        return Ok(result);
    }

    public sealed record ValidateUrlRequest(string Url);
}
