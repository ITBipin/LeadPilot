using LeadPilot.Application.Interfaces;
using LeadPilot.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LeadPilot.Infrastructure.Scheduling;

/// <summary>
/// Background scheduler executing compliant LinkedIn-only discovery runs at:
/// - 08:00 AM IST
/// - 01:30 PM IST
/// - 06:00 PM IST
/// Respects the daily target of 10 unique leads across all 3 runs.
/// </summary>
public class DiscoverySchedulerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DiscoverySchedulerService> _logger;

    public DiscoverySchedulerService(
        IServiceScopeFactory scopeFactory,
        ILogger<DiscoverySchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("LeadPilot IST Discovery Scheduler started. Slots: 08:00 IST, 13:30 IST, 18:00 IST.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var (nextRunUtc, slotLabel) = IstScheduleHelper.GetNextSlot(DateTimeOffset.UtcNow);
            var delay = nextRunUtc - DateTimeOffset.UtcNow;

            if (delay > TimeSpan.Zero)
            {
                _logger.LogInformation("Next scheduled LinkedIn discovery run ({Slot}) at {UtcTime:u} (in {Hours:F1}h).",
                    slotLabel, nextRunUtc, delay.TotalHours);
                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var settingsStore = scope.ServiceProvider.GetRequiredService<ISettingsStore>();
                var settings = await settingsStore.GetRuntimeSettingsAsync(stoppingToken);

                if (!settings.SchedulerEnabled)
                {
                    _logger.LogInformation("Scheduled slot {Slot} skipped because scheduler is paused in settings.", slotLabel);
                    continue;
                }

                var orchestrator = scope.ServiceProvider.GetRequiredService<IDiscoveryOrchestrator>();
                var result = await orchestrator.RunDiscoveryAsync("Scheduled", slotLabel, true, stoppingToken);
                _logger.LogInformation("Scheduled discovery run {Slot} finished: {Summary}", slotLabel, result.Summary);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error executing scheduled discovery slot {Slot}", slotLabel);
            }

            // Small guard delay to prevent double-firing on the exact second
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
