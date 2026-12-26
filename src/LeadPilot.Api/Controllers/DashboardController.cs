using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace LeadPilot.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly ILeadService _leadService;
    private readonly ISettingsStore _settingsStore;

    public DashboardController(ILeadService leadService, ISettingsStore settingsStore)
    {
        _leadService = leadService;
        _settingsStore = settingsStore;
    }

    [HttpGet("metrics")]
    public async Task<ActionResult<DashboardMetricsDto>> GetMetrics(CancellationToken ct)
    {
        var metrics = await _leadService.GetDashboardMetricsAsync(ct);
        return Ok(metrics);
    }

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken ct)
    {
        var profile = await _settingsStore.GetDeveloperProfileAsync(ct);
        return Ok(profile);
    }
}
