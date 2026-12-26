# LeadPilot — LinkedIn-Only Freelance Client Acquisition Agent

LeadPilot is a Windows-first, AI-powered, **strictly LinkedIn-only**, **human-in-the-loop** freelance client acquisition assistant built for a Senior / Lead Full Stack .NET Developer (9+ years experience: C#, .NET 8, ASP.NET Core, Web API, Microservices, React, Angular, TypeScript, SQL Server, MongoDB, PostgreSQL, Redis, Microsoft Azure, Clean Architecture, CQRS, Event-Driven Architecture).

## Core Guarantees

1. **Strict LinkedIn-Only Source Enforcement**
   - Every lead URL is validated and canonicalized by `LinkedInUrlValidator`.
   - Only `linkedin.com/in/...`, `linkedin.com/company/...`, `linkedin.com/posts/...`, `linkedin.com/feed/update/...`, and `linkedin.com/pulse/...` URLs are accepted.
   - All external platforms (`upwork.com`, `fiverr.com`, `freelancer.com`, `indeed.com`, `naukri.com`, `glassdoor.com`, `wellfound.com`, `google.com`, spoofed domains, and redirect wrappers) are rejected with clear explanations.
   - **Never invents leads**: unavailable fields are explicitly marked `"Not verified"`, and scheduled runs honestly report actual verified counts (e.g., `0/10` or `3/10`).
   - **No scraping or Terms violations**: LeadPilot never bypasses LinkedIn login, CAPTCHA, access restrictions, or rate limits.

2. **Human-in-the-Loop Control (Zero Automation)**
   - LeadPilot never sends connection requests, sends messages, likes, comments, follows, or applies to jobs.
   - Connection requests are capped at **300 characters** (enforced both in prompts and server-side).
   - Every status transition (`New Lead` → `Approved` → `Connection Request Sent` → `Connected` → `Message Sent` → `Replied` → `Follow-up Required` → `Interested` → `Meeting Scheduled` → `Converted` / `Rejected`) is manually performed and recorded in `LeadStatusHistories`.

3. **Daily IST Discovery Schedule**
   - `DiscoverySchedulerService` runs via ASP.NET Core `BackgroundService` at:
     - **08:00 AM IST**
     - **01:30 PM IST**
     - **06:00 PM IST**
   - Enforces a daily target of **10 unique qualified leads/day** across all 3 runs without repeating profiles or posts.

4. **Configurable AI Providers + Encrypted Secrets**
   - Supports **LocalHeuristic** (built-in, works out of the box with no API key), **OpenAI / Compatible** (OpenAI, Azure OpenAI, Groq, OpenRouter), **Google Gemini**, **Anthropic Claude**, and **Ollama** (local LLM).
   - API keys and optional official LinkedIn API tokens are encrypted at rest via ASP.NET Core **Data Protection** (`keys/` is gitignored) and never returned unmasked.

## Architecture

Clean Architecture matching `.NET 8`:
- `src/LeadPilot.Domain` — Entities, enums, `LinkedInUrlValidator`, company normalization, 300-char limit guard.
- `src/LeadPilot.Application` — DTOs, service contracts, `LocalHeuristicLeadAnalyzer`, `LinkedInSearchQueryBuilder`, `IstScheduleHelper`.
- `src/LeadPilot.Infrastructure` — EF Core SQLite (`LeadPilotDbContext`), `SettingsStore` (encrypted secrets), LLM clients, `OfficialLinkedInApiProvider`, `DiscoveryOrchestrator`, `LeadService`, `LeadExportService` (CSV + ClosedXML Excel `.xlsx`), `DiscoverySchedulerService`.
- `src/LeadPilot.Api` — ASP.NET Core Web API (.NET 8), Swagger UI (Development), serves built React SPA from `wwwroot/`.
- `frontend/` — React 18 + TypeScript + Vite + Tailwind CSS responsive dashboard.
- `tests/LeadPilot.Tests` — xUnit tests covering URL validation, scoring, recruiter exclusion, `"Not verified"` defaults, duplicate prevention, IST schedule calculation, and CSV/Excel exports.

## Quick Start (Windows)

### Option A: Double-Click Launcher
Double-click `start-leadpilot.bat` (or run `.\start-leadpilot.ps1`).
It serves both the API and the React dashboard at `http://localhost:5095` and opens it in a standalone Edge/Chrome app window.

### Option B: Developer Mode
```powershell
# Terminal 1 — Backend API (.NET 8, Swagger at http://localhost:5095/swagger)
dotnet run --project src/LeadPilot.Api

# Terminal 2 — React Dev Server (http://localhost:5173 with proxy to :5095)
npm --prefix frontend run dev
```

### Rebuild Dashboard into API (`wwwroot`)
```powershell
npm --prefix frontend run build
```

### Windows Daily 9:00 AM Task Scheduler
Runs LeadPilot automatically every day at **09:00 AM IST** (even if the app was closed overnight), starts the local API if needed, triggers `POST /api/discovery/run`, logs execution to `logs/daily-9am-scheduler.log`, and opens the review dashboard:

```powershell
# Register daily 9:00 AM Windows Scheduled Task
.\scripts\setup-daily-9am-scheduler.ps1

# Optional: run headless without opening the browser window
.\scripts\setup-daily-9am-scheduler.ps1 -NoBrowser

# Test the runner immediately (without opening browser)
.\scripts\run-daily-9am-task.ps1 -NoBrowser

# Remove the scheduled task
.\scripts\remove-daily-9am-scheduler.ps1
```

### Run Tests
```powershell
dotnet test LeadPilot.sln
```

## Configuration & Security
- Copy `.env.example` to `.env` if passing environment variables, or configure providers directly in **AI & Settings** inside the dashboard.
- You can also use `dotnet user-secrets` for local secrets.
- `data/` (SQLite database), `keys/` (Data Protection keys), `.env`, and `src/LeadPilot.Api/wwwroot/` are excluded via `.gitignore`.
- Never commit API keys, OAuth tokens, or personal credentials.
