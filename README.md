# Career Intelligence

Career Intelligence is a deterministic job-opportunity review app for capturing a job posting, preserving the raw text, evaluating it against a seeded leadership profile, and surfacing an explainable recommendation in a Blazor UI.

## Current Vertical Slice

- Submit a job posting with company, title, location, optional source URL, and raw posting text
- Normalize and hash submissions to detect duplicates
- Evaluate a posting against a seeded career profile without LLMs or external APIs
- Persist opportunities, evaluations, and findings in SQLite
- Browse opportunities, review detailed findings, and change status in the UI

## Prerequisites

- .NET SDK 10.0.302 in this environment
- EF Core SQLite packages restored from NuGet

## Database Setup

The app uses SQLite with the default connection string:

`Data Source=career-intelligence.db`

The startup initializer applies pending migrations and seeds the profile if it is missing.

## Migrations

```powershell
dotnet ef migrations add InitialCreate --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
dotnet ef database update --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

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
- `CareerIntelligence.Application`: deterministic evaluator plus submit, query, and status services
- `CareerIntelligence.Infrastructure`: EF Core, SQLite, migrations, seeding, and persistence implementations
- `CareerIntelligence.Web`: Blazor interactive server UI

## Deferred Features

- Authentication and authorization
- Scheduled or automated job discovery
- External APIs and LLM-based evaluation
- Notifications and workflow automation
