using LeadPilot.Application.DTOs;
using LeadPilot.Application.Interfaces;
using LeadPilot.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace LeadPilot.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SettingsController : ControllerBase
{
    private readonly ISettingsStore _settingsStore;
    private readonly IEnumerable<ILlmClient> _llmClients;

    public SettingsController(ISettingsStore settingsStore, IEnumerable<ILlmClient> llmClients)
    {
        _settingsStore = settingsStore;
        _llmClients = llmClients;
    }

    [HttpGet]
    public async Task<ActionResult<AiSettingsDto>> Get(CancellationToken ct)
    {
        return Ok(await _settingsStore.GetPublicSettingsAsync(ct));
    }

    [HttpPut]
    public async Task<ActionResult<AiSettingsDto>> Update([FromBody] UpdateAiSettingsRequest request, CancellationToken ct)
    {
        return Ok(await _settingsStore.UpdateSettingsAsync(request, ct));
    }

    [HttpPost("test-ai")]
    public async Task<IActionResult> TestAiConnection(CancellationToken ct)
    {
        var runtime = await _settingsStore.GetRuntimeSettingsAsync(ct);
        if (runtime.Provider == AiProviderType.LocalHeuristic)
        {
            return Ok(new { success = true, message = "Local Heuristic analyzer is built-in and ready (no API key required)." });
        }

        var client = _llmClients.FirstOrDefault(c => c.ProviderType == runtime.Provider);
        if (client is null)
        {
            return BadRequest(new { success = false, message = $"No client registered for {runtime.Provider}." });
        }

        var (success, message) = await client.TestConnectionAsync(runtime, ct);
        return success ? Ok(new { success, message }) : BadRequest(new { success, message });
    }
}
