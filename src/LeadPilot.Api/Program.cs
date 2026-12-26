using System.Text.Json.Serialization;
using LeadPilot.Infrastructure;
using LeadPilot.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Persist Data Protection keys locally (gitignored) so encrypted API keys survive restarts on Windows.
var keysDir = Path.Combine(builder.Environment.ContentRootPath, "keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .SetApplicationName("LeadPilot")
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "LeadPilot API — LinkedIn-Only Freelance Client Acquisition Agent",
        Version = "v1",
        Description = "Compliant, human-in-the-loop LinkedIn-only lead qualification, draft generation, and tracking API."
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("LocalDev", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:5095", "http://127.0.0.1:5095")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var enableScheduler = !builder.Configuration.GetValue("LeadPilot:DisableScheduler", false);
builder.Services.AddLeadPilotInfrastructure(builder.Configuration, builder.Environment.ContentRootPath, enableScheduler);

var app = builder.Build();

// Ensure SQLite database & schema exist cleanly on startup (zero manual migration steps required for Windows app)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LeadPilotDbContext>();
    if (db.Database.IsSqlite())
    {
        await db.Database.EnsureCreatedAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("LocalDev");
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "Healthy",
    app = "LeadPilot",
    mode = "LinkedIn-Only (Human-in-the-Loop)",
    timestampUtc = DateTimeOffset.UtcNow
}));

app.MapControllers();
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }
