# Career Intelligence

Career Intelligence is a deterministic job-opportunity review app for capturing a job posting, preserving the raw text, evaluating it against a seeded leadership profile, and surfacing an explainable recommendation in a Blazor UI.

## Current Vertical Slice

- Submit a job posting with company, title, location, optional source URL, and raw posting text
- Normalize and hash submissions to detect duplicates
- Evaluate a posting against a seeded career profile without LLMs or external APIs
- Persist opportunities, evaluations, and findings in SQLite
- Browse opportunities, review detailed findings, and change status in the UI
- Edit an existing opportunity and automatically create a new deterministic evaluation when meaningful fields change
- Preserve immutable evaluation history and surface the newest evaluation as the current one
- Manually trigger deterministic re-evaluation from the opportunity details page

## Prerequisites

- .NET SDK 10.0.302 in this environment
- EF Core SQLite packages restored from NuGet

## Package Management

This repository uses central package management via `Directory.Packages.props` for explicit NuGet package versions.
Framework references remain project-local.

`SQLitePCLRaw.bundle_e_sqlite3` is pinned explicitly because the latest stable EF Core `10.0.x` line still resolves the older vulnerable `2.1.11` bundle transitively.

## Dependency Audit

Use this command to check the current vulnerability state:

```powershell
dotnet list .\CareerIntelligence.sln package --vulnerable --include-transitive
```

If `NU1900` appears intermittently, the likely cause is temporary inability to fetch vulnerability metadata from `https://api.nuget.org/v3/index.json`. Package restore and build can still succeed when local packages are already present.

## Database Setup

The app uses SQLite with the default connection string:

`Data Source=career-intelligence.db`

The startup initializer applies pending migrations and seeds the profile if it is missing.

## Migrations

```powershell
dotnet ef migrations add InitialCreate --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
dotnet ef migrations add AddEvaluationHistory --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
dotnet ef database update --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Existing databases created from `InitialCreate` should be updated with `dotnet ef database update` so the new `EvaluatorVersion`, `Trigger`, and non-unique history index are applied.

## Launch

```powershell
dotnet run --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Open `/opportunities` after launch.

## Tests

```powershell
dotnet test .\CareerIntelligence.sln
```

## Architecture Overview

- `CareerIntelligence.Domain`: aggregates, enums, validation, and content hashing
- `CareerIntelligence.Application`: deterministic evaluator plus submit, query, edit, re-evaluation, and status services
- `CareerIntelligence.Infrastructure`: EF Core, SQLite, migrations, seeding, and persistence implementations
- `CareerIntelligence.Web`: Blazor interactive server UI

## Evaluation Semantics

- Every deterministic run produces a new `JobEvaluation` row linked to the opportunity.
- `InitialSubmission`, `OpportunityEdited`, and `ManualReevaluation` are stored explicitly as evaluation triggers.
- Evaluation history is immutable; the current evaluation is the newest one by evaluation timestamp, with ID as the tie-breaker.
- Editing only the source URL updates the opportunity record but does not trigger a fresh evaluation.

## Deferred Features

- Authentication and authorization
- Scheduled or automated job discovery
- External APIs and LLM-based evaluation
- Notifications and workflow automation
