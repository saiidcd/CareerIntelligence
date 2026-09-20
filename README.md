# Career Intelligence

Career Intelligence is a job-opportunity review app for capturing a posting, preserving the raw text, evaluating it against a seeded leadership profile, and surfacing an explainable recommendation in a Blazor UI. Extraction stays deterministic-first, with an optional AI fallback for missing or weak fields during review.

## Current Vertical Slice

- Paste a raw job posting, optionally add a source URL, and run deterministic extraction
- Submit a public job-posting URL and retrieve public page content safely before running extraction
- Optionally enable AI-assisted fallback for missing or low-confidence extraction fields
- Review extracted company, title, location, work arrangement, employment type, compensation, and qualifications before submission
- Confirm corrected values as the authoritative normalized opportunity data
- Normalize and hash submissions to detect duplicates
- Evaluate a posting against a seeded career profile without using AI during scoring or final confirmation
- Persist opportunities, evaluations, and findings in SQLite
- Browse opportunities, review detailed findings, and change status in the UI
- Edit an existing opportunity and automatically create a new deterministic evaluation when meaningful fields change
- Preserve immutable evaluation history and surface the newest evaluation as the current one
- Manually trigger deterministic re-evaluation from the opportunity details page
- Distinguish missing evidence from negative evidence so incomplete postings are not treated as confirmed mismatches
- Surface observed fit, potential fit, evidence completeness, and provisional recommendations
- Start a 1:1 `JobApplication` from an opportunity and track stage, contact, notes, follow-up, and append-only timeline history
- Review all applications on `/applications` with active, waiting, interviewing, offer, and closed filters plus overdue follow-up ordering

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

The latest migration for the extraction-quality hardening slice is:

```powershell
dotnet ef migrations add AddEmploymentType --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Existing opportunities created before this migration are upgraded with `EmploymentType.Unknown`, and historical evaluations remain unchanged.

The latest migration for the evaluation-completeness slice is:

```powershell
dotnet ef migrations add AddEvaluationCompleteness --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Existing evaluations created before this migration are backfilled conservatively with:

- `ObservedScore = TotalScore`
- `PotentialScore = TotalScore`
- `EvidenceCompletenessPercent = 0`
- `CompletenessStatus = Unknown`
- `IsProvisional = false`

This preserves history without pretending older evaluations were measured with the new completeness rules.

The latest migration for the application-tracking slice is:

```powershell
dotnet ef migrations add AddJobApplications --project .\src\CareerIntelligence.Infrastructure\CareerIntelligence.Infrastructure.csproj --startup-project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Existing databases are upgraded in place with new `JobApplications` and `ApplicationActivities` tables. Existing opportunities and evaluations remain intact.

## Launch

```powershell
dotnet run --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

Open `/opportunities` after launch.
Open `/applications` to review the application tracker view.

## Submission Workflow

The primary opportunity-creation flow is now route-based:

- `/opportunities/new`
- `/opportunities/new/review`

Step 1 supports two ingestion modes:

- `Paste job posting`
- `Enter public job URL`

Paste mode collects:

- raw posting text, required, minimum 100 characters
- source URL, optional, HTTP or HTTPS only

URL mode collects:

- a public job-posting URL, required, HTTP or HTTPS only

Step 2 shows extraction proposals with restrained confidence labels:

- `High confidence`
- `Medium confidence`
- `Low confidence`
- `Not found`

The review page also shows proposal sources in a restrained format:

- `Deterministic`
- `AI-assisted`
- `Not found`

The review form is authoritative. Users can correct or complete any field before the opportunity is created. Confidence belongs only to the extraction proposal and is not stored as confirmed domain data.

Work arrangement and employment type are intentionally separate:

- `Remote`, `Hybrid`, and `On-site` describe where the work happens.
- `Full-time`, `Part-time`, `Contract`, `Temporary`, and `Internship` describe the employment relationship.

Extraction draft state is kept in a scoped in-memory Blazor service per interactive server circuit. Refreshing the browser or losing the circuit can discard an unsubmitted draft.

When URL ingestion succeeds, the review step also shows:

- that the draft came from a URL
- the final redirected URL when it differs from the submitted URL
- whether the page content came from structured job data, main content, heuristic content, or plain text
- non-blocking retrieval warnings

## Optional AI Fallback

The extraction chain is:

```text
Deterministic extraction
        |
Weak-field selection
        |
Optional AI extraction
        |
Conservative merge
        |
User confirmation
```

For public job URLs, the retrieval pipeline now also separates page metadata from description content before review:

```text
Page metadata extraction
        +
Description content extraction
        |
Conservative proposal merge
        |
Optional AI fallback
        |
User confirmation
```

Principle: `AI proposes; the user confirms.`

Behavior:

- Deterministic extraction always runs first.
- AI fallback is requested only for missing or low-confidence fields by default.
- Deterministic high-confidence values are never replaced automatically.
- If AI is disabled, missing, times out, or returns invalid output, the app shows deterministic results and remains usable.
- Final submission and later re-evaluation do not call the AI provider.

## AI Configuration

AI fallback is disabled by default and the app starts normally with no AI credentials.

Example configuration:

```json
{
  "AI": {
    "Extraction": {
      "Enabled": false,
      "Provider": "OpenAI",
      "Model": null,
      "TimeoutSeconds": 30,
      "FallbackThreshold": "Low"
    }
  }
}
```

Configuration and secrets are intentionally separated:

- `AI:Extraction:*` holds non-secret behavior such as enablement, model selection, timeout, and fallback threshold.
- `AI:Extraction:ApiKey` is a secret and should come from User Secrets or environment variables, not source control or the database.
- The `/settings/ai` page shows status only. It never displays the API key value.

Recommended local-development workflow in Visual Studio:

1. Right-click `CareerIntelligence.Web`.
2. Choose `Manage User Secrets`.
3. Add values like these:

```json
{
  "AI": {
    "Extraction": {
      "ApiKey": "your-api-key",
      "Enabled": true,
      "Model": "gpt-5-mini"
    }
  }
}
```

Equivalent CLI commands if you prefer the terminal:

```powershell
dotnet user-secrets init --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
dotnet user-secrets set "AI:Extraction:ApiKey" "your-api-key" --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
dotnet user-secrets set "AI:Extraction:Enabled" "true" --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
dotnet user-secrets set "AI:Extraction:Model" "gpt-5-mini" --project .\src\CareerIntelligence.Web\CareerIntelligence.Web.csproj
```

For backward compatibility, the app still recognizes `OpenAI:ApiKey` if it already exists locally, but new setup should use `AI:Extraction:ApiKey`.

OpenAI API usage is billed separately from ChatGPT subscriptions such as ChatGPT Plus. Treat API enablement as a separate provider configuration step for local development and deployment.

If AI is enabled but incomplete or unavailable, the app falls back to deterministic extraction and shows a friendly warning instead of a stack trace.

## Public URL Ingestion

Public job-page retrieval is optional and does not replace pasted-text ingestion.

Workflow:

```text
Public URL
    |
Safe retrieval
    |
Structured-data or HTML extraction
    |
Existing extraction provider chain
    |
User confirmation
```

Supported public page types in this slice include ordinary company careers pages and public ATS-hosted postings when they can be retrieved without authentication or browser-only rendering.

Supported response types:

- `text/html`
- `application/xhtml+xml`
- `text/plain`

Not supported in this slice:

- PDF retrieval
- authenticated page retrieval
- browser-rendered JavaScript execution
- LinkedIn scraping
- anti-bot bypasses
- headless browsers

If a page cannot be retrieved cleanly, the UI keeps the entered URL, stays on `/opportunities/new`, and shows a paste-text fallback message.

### Retrieval Limits

Default retrieval configuration:

```json
{
  "JobPageRetrieval": {
    "TimeoutSeconds": 15,
    "MaximumResponseBytes": 2000000,
    "MaximumRedirects": 5,
    "MinimumExtractedTextLength": 100
  }
}
```

The app:

- follows redirects only up to the configured limit
- revalidates every redirect target
- stops reading when the response exceeds the configured byte limit
- rejects unsupported content types
- never stores raw HTML in the database

### SSRF Protections

URL retrieval is treated as security-sensitive.

The app accepts only public `http` and `https` URLs and rejects:

- `file:`
- `ftp:`
- `data:`
- `javascript:`
- `mailto:`
- embedded credentials

Before each request, including redirects, hostname resolution is validated to block:

- loopback addresses
- private IPv4 ranges
- link-local ranges
- multicast ranges
- unspecified addresses
- private and link-local IPv6 ranges
- localhost aliases
- well-known metadata destinations such as `169.254.169.254`

### Structured and HTML Extraction

The app first inspects JSON-LD blocks for schema.org `JobPosting` data. When usable structured data is found, it is normalized into readable posting text and still passed through the existing deterministic-plus-optional-AI extraction chain. Structured metadata is never treated as user-confirmed opportunity data.

If usable `JobPosting` structured data is absent, the app extracts readable text from the retrieved HTML. It ignores obvious site chrome such as scripts, styles, navigation, footers, cookie banners, sign-in controls, save/apply controls, and related-job sections, then preserves headings, paragraphs, list items, and metadata boundaries where possible.

The extractor also:

- preserves metadata hints for company, title, location, work arrangement, and employment type
- filters posting telemetry such as `4 days ago` and `38 applicants`
- keeps strong metadata from being overwritten by weaker text inference or AI fallback
- preserves salary ranges even when currency remains unknown or only inferred conservatively
- treats compensation text, minimum, maximum, and currency as independently confident fields

### Dynamic, Login-Gated, and LinkedIn Pages

The application retrieves only public page content. It does not bypass authentication, bot protection, or browser-only rendering.

If a page is:

- login-gated
- challenge-protected
- dynamically rendered with little server-side content
- incomplete as a public posting

the app returns a friendly fallback and asks the user to paste the posting text instead.

For LinkedIn URLs specifically, the app attempts only ordinary unauthenticated HTTP retrieval. It does not add cookies, credentials, browser emulation, or anti-bot bypasses.

## Tests

```powershell
dotnet test .\CareerIntelligence.sln
```

## Architecture Overview

- `CareerIntelligence.Domain`: aggregates, enums, validation, and content hashing
- `CareerIntelligence.Application`: deterministic extractor and evaluator plus submit, query, edit, re-evaluation, status, and application-tracking services
- `CareerIntelligence.Infrastructure`: EF Core, SQLite, migrations, seeding, and persistence implementations
- `CareerIntelligence.Web`: Blazor interactive server UI

## Opportunity And Application Tracking

The model is intentionally separated:

```text
Opportunity
    |
    +-- evaluation history
    |
    +-- optional 1:1 JobApplication
              |
              +-- append-only ApplicationActivity timeline
```

- `Opportunity` represents a discovered job posting and its evaluation history.
- `JobApplication` represents the user-managed pursuit of that job.
- Editing notes or metadata updates the current application record without rewriting the timeline.
- Stage changes append a `StageChanged` activity automatically and update `LastActivityAt`.
- Terminal stages such as `Accepted`, `Rejected`, `Withdrawn`, and `Closed` require explicit reopen behavior before moving back into an active pipeline stage.

## Evaluation Semantics

- Every deterministic run produces a new `JobEvaluation` row linked to the opportunity.
- Application tracking does not modify historical evaluations; it layers user workflow state on top of the evaluated opportunity.
- `InitialSubmission`, `OpportunityEdited`, and `ManualReevaluation` are stored explicitly as evaluation triggers.
- Evaluation history is immutable; the current evaluation is the newest one by evaluation timestamp, with ID as the tie-breaker.
- Editing only the source URL updates the opportunity record but does not trigger a fresh evaluation.
- New evaluations created by this slice use evaluator version `deterministic-v4`.
- Historical evaluations keep their original stored evaluator version.
- `TotalScore` remains as the persisted backward-compatible observed score.
- `ObservedScore` is the score supported by confirmed evidence.
- `PotentialScore` is an upper-bound estimate of how high the role could score if missing evidence later turns favorable. It is not a prediction.
- `EvidenceCompletenessPercent` measures how much of the structured evaluation surface was available.
- `CompletenessStatus` uses deterministic thresholds:
  - `0-39`: `Incomplete`
  - `40-69`: `PartiallyComplete`
  - `70-89`: `SubstantiallyComplete`
  - `90-100`: `Complete`
- `Unknown` completeness is reserved for legacy evaluations that predate completeness measurement.
- Principle: `Unknown is not the same as negative.`
- Missing work arrangement, location eligibility, compensation, responsibilities, or qualifications create `Unknown` findings with zero negative score impact instead of confirmed mismatch penalties.
- Apply recommendations are blocked when critical eligibility is still unknown:
  - remote status for remote-only searches
  - Canadian location eligibility
  - compensation confirmation when the profile minimum salary is a hard requirement
- In those cases the UI shows `Review - provisional` so the user can confirm eligibility before treating the role as apply-ready.

## Extraction Notes

- Extraction is deterministic, explainable, and has no database, network, clock, or UI dependency.
- Evidence excerpts are bounded and copied from the posting so the review screen can explain why a value was proposed.
- Structured fields such as work arrangement, compensation, responsibilities, and qualifications are used by the evaluator when they are more reliable than re-parsing raw text.
- Compensation ranges can be preserved even when currency is unset or only inferred at medium confidence from explicit Canadian context.
- AI-backed extraction is optional, requests only weak fields, and merges conservatively into the review proposal.

## Known Limitations

- Public URL ingestion still does not execute browser-only JavaScript.
- Metadata hints are proposals, not trusted domain values.
- Currency inference is intentionally conservative and does not convert currencies.
- Manual live-page validation is still required before claiming a specific public page is fixed end-to-end.
- The application tracker currently supports a single application per opportunity.
- Follow-up reminders are stored but not automated yet.
- Timeline entries are append-only, but there is not yet a dedicated “reopen” audit event beyond the stage change itself.

## Privacy and Logging

- Raw job postings are not logged routinely.
- Prompt content is not logged routinely.
- API keys are never stored in source control and must not be logged.
- Job postings are sent to the configured AI provider only when AI fallback is enabled.
- Retrieved raw HTML is not persisted and is not logged routinely.
- Routine logs prefer sanitized URLs without query strings or fragments.
- DNS safety failures are logged categorically rather than with detailed resolver output.
- Tests use fakes and do not require live AI credentials.

## Deferred Features

- Authentication and authorization
- Scheduled or automated job discovery
- External APIs and LLM-based evaluation
- Notifications and workflow automation
