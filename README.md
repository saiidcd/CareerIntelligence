# Career Intelligence

Career Intelligence is a deterministic job-opportunity review app for capturing a job posting, preserving the raw text, evaluating it against a seeded leadership profile, and surfacing an explainable recommendation in a Blazor UI.

## Current Vertical Slice

- Paste a raw job posting, optionally add a source URL, and run deterministic extraction
- Review extracted company, title, location, work arrangement, compensation, and qualifications before submission
- Confirm corrected values as the authoritative normalized opportunity data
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

The latest migration for the structured extraction slice is:

```powershell
dotnet ef migrations add AddStructuredJobPostingFields --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj
```

Existing databases created before this slice should be updated so `WorkArrangement` backfills to `Unknown` and the new structured opportunity fields are added without rewriting historical evaluations.

## Launch

```powershell
dotnet run --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Open `/opportunities` after launch.

## Submission Workflow

The primary opportunity-creation flow is now route-based:

- `/opportunities/new`
- `/opportunities/new/review`

Step 1 collects:

- raw posting text, required, minimum 100 characters
- source URL, optional, HTTP or HTTPS only

Step 2 shows deterministic extraction proposals with restrained confidence labels:

- `High confidence`
- `Medium confidence`
- `Low confidence`
- `Not found`

The review form is authoritative. Users can correct or complete any field before the opportunity is created. Confidence belongs only to the extraction proposal and is not stored as confirmed domain data.

Extraction draft state is kept in a scoped in-memory Blazor service per interactive server circuit. Refreshing the browser or losing the circuit can discard an unsubmitted draft.

## Tests

```powershell
dotnet test .\CareerIntelligence.sln
```

## Architecture Overview

- `CareerIntelligence.Domain`: aggregates, enums, validation, and content hashing
- `CareerIntelligence.Application`: deterministic extractor and evaluator plus submit, query, edit, re-evaluation, and status services
- `CareerIntelligence.Infrastructure`: EF Core, SQLite, migrations, seeding, and persistence implementations
- `CareerIntelligence.Web`: Blazor interactive server UI

## Evaluation Semantics

- Every deterministic run produces a new `JobEvaluation` row linked to the opportunity.
- `InitialSubmission`, `OpportunityEdited`, and `ManualReevaluation` are stored explicitly as evaluation triggers.
- Evaluation history is immutable; the current evaluation is the newest one by evaluation timestamp, with ID as the tie-breaker.
- Editing only the source URL updates the opportunity record but does not trigger a fresh evaluation.
- New evaluations created by this slice use evaluator version `deterministic-v2`.
- Historical evaluations keep their original stored evaluator version.

## Deterministic Extraction

- Extraction is deterministic, explainable, and has no database, network, clock, or UI dependency.
- Evidence excerpts are bounded and copied from the posting so the review screen can explain why a value was proposed.
- Structured fields such as work arrangement, compensation, responsibilities, and qualifications are used by the evaluator when they are more reliable than re-parsing raw text.
- LLM-backed extraction is intentionally deferred. See [docs/future-extraction-provider-chain.md](/D:/Personal/Career%20Intelligence/docs/future-extraction-provider-chain.md).

## Deferred Features

- Authentication and authorization
- Scheduled or automated job discovery
- External APIs and LLM-based evaluation
- Notifications and workflow automation
