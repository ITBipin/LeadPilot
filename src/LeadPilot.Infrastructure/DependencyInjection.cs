using LeadPilot.Application.Interfaces;
using LeadPilot.Domain.Enums;
using LeadPilot.Infrastructure.Persistence;
using LeadPilot.Infrastructure.Scheduling;
using LeadPilot.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LeadPilot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLeadPilotInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath,
        bool enableScheduler = true)
    {
        var rawConn = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=data/leadpilot.db";
        var dbPath = ResolveDatabasePath(rawConn, contentRootPath);
        var finalConn = $"Data Source={dbPath}";

        services.AddDbContext<LeadPilotDbContext>(options =>
            options.UseSqlite(finalConn));

        services.AddHttpClient("LlmClient", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(45);
        });

        services.AddHttpClient("LinkedInApi", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
        });

        services.AddScoped<ISettingsStore, SettingsStore>();

        // Configurable LLM provider clients
        services.AddScoped<ILlmClient>(sp => new OpenAiCompatibleLlmClient(
            AiProviderType.OpenAI,
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<ILogger<OpenAiCompatibleLlmClient>>()));

        services.AddScoped<ILlmClient>(sp => new OpenAiCompatibleLlmClient(
            AiProviderType.Ollama,
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<ILogger<OpenAiCompatibleLlmClient>>()));

        services.AddScoped<ILlmClient, GeminiLlmClient>();
        services.AddScoped<ILlmClient, AnthropicLlmClient>();

        services.AddScoped<ILeadQualificationService, LeadQualificationService>();
        services.AddScoped<ILinkedInSourceProvider, OfficialLinkedInApiProvider>();
        services.AddScoped<ILeadExportService, LeadExportService>();
        services.AddScoped<IDiscoveryOrchestrator, DiscoveryOrchestrator>();
        services.AddScoped<ILeadService, LeadService>();

        if (enableScheduler)
        {
            services.AddHostedService<DiscoverySchedulerService>();
        }

        return services;
    }

    private static string ResolveDatabasePath(string connectionString, string contentRootPath)
    {
        const string prefix = "Data Source=";
        var pathPart = connectionString.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? connectionString[prefix.Length..].Trim()
            : "data/leadpilot.db";

        var fullPath = Path.IsPathRooted(pathPart)
            ? pathPart
            : Path.GetFullPath(Path.Combine(contentRootPath, pathPart));

        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        return fullPath;
    }
}
