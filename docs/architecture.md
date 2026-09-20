# Architecture

## Responsibilities

- `CareerIntelligence.Domain` owns the model, validation rules, status transitions, enums, and content normalization and hashing.
- `CareerIntelligence.Application` owns use-case orchestration, deterministic evaluation, DTOs, and service contracts.
- `CareerIntelligence.Infrastructure` owns EF Core, SQLite, persistence, migrations, and seeded profile data.
- `CareerIntelligence.Web` owns the Blazor UI and user-facing interaction flow.
- `CareerIntelligence.Infrastructure.AI` owns provider-specific composition, configuration projection, and safe health-check wiring.
- `CareerIntelligence.Infrastructure.WebIngestion` owns public URL retrieval, SSRF protections, redirect handling, and HTML / JSON-LD parsing.
- Provider-specific AI registration stays out of `Program.cs`, while extraction contracts remain provider-neutral in Application.

## Dependency Direction

- `Application -> Domain`
- `Infrastructure -> Application, Domain`
- `Web -> Application, Infrastructure`

## AI Configuration Boundary

- `AI:Extraction:*` holds configuration preferences such as provider, model, timeout, enablement, and fallback threshold.
- `AI:Extraction:ApiKey` is treated as a secret input and should come from User Secrets, environment variables, or deployment secret stores.
- The UI can read status derived from configuration and secret presence, but it never reads back or renders the secret value itself.
- The settings page in this slice is read-only and configuration-backed. Changing values still requires an app restart.
- `Program.cs` only composes the feature. Provider-specific chat-client construction lives in `Infrastructure.AI.AddCareerIntelligenceAiExtensions`.

## URL Ingestion Workflow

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

- `IJobPostingUrlIngestionService` in Application orchestrates URL validation, retrieval, content extraction, and reuse of the existing extraction-provider chain.
- `IWebPageRetriever` handles HTTP retrieval only.
- `IJobPageContentExtractor` handles structured-data parsing and readable-content extraction only.
- The Web layer consumes safe workflow results and does not depend directly on `HttpClient`, HTML parsers, or retrieval internals.

## Safe Retrieval Boundary

- Only public `http` and `https` destinations are allowed.
- Destination validation happens before the first request and again after every redirect.
- SSRF protections block loopback, private, link-local, multicast, unspecified, and metadata-service destinations.
- Redirects are manual and bounded by configuration.
- `IHttpClientFactory` configures a dedicated retriever client with no cookies, no credentials, no automatic authentication, and no browser-session state.
- Response bodies are streamed with a configured size limit instead of being buffered without bounds.
- Raw HTML is not persisted to the opportunity database.

## Vertical Slice Notes

- Duplicate detection is based on a deterministic SHA-256 hash over normalized company, title, and posting text.
- Opportunity creation now uses a two-step paste, review, and confirm workflow rather than direct form submission in the primary UI.
- `Opportunity` stores normalized structured fields for work arrangement, remote policy, compensation, and qualification sections in addition to the original raw posting text.
- The review step shows extraction confidence and bounded evidence, but user confirmation remains the authoritative source of persisted values.
- Temporary extraction draft state lives in a scoped in-memory Blazor service per interactive server circuit and is intentionally not persisted to the main opportunity tables.
- The deterministic extractor has no database, network, clock, or UI dependency.
- The evaluator has no database dependency and produces explainable findings for every scoring decision.
- The evaluator prefers structured fields when available and stamps new evaluations with `deterministic-v2`.
- Query results are projected to DTOs before they reach the UI.
- `Opportunity` is the aggregate root and now owns a one-to-many evaluation history rather than a single mutable evaluation reference.
- `JobApplication` is a separate aggregate linked 1:1 to `Opportunity` so application tracking does not bloat the posting model.
- `ApplicationActivity` is append-only and captures the application timeline independently from evaluation history.
- The application layer treats evaluation history as append-only; edits can add a new deterministic evaluation, but they do not overwrite prior results.
- The application layer treats application activity as append-only; notes and metadata updates mutate the application record, while stage changes and manual activities extend the timeline.
- The current evaluation is derived from the newest history item by `EvaluatedAt`, then `Id` as a deterministic tie-breaker.
- `ISystemClock` is the minimal time abstraction used by submit, edit, re-evaluation, and status changes so timestamps remain deterministic in tests.

## Application Tracking Flow

1. The user opens an evaluated opportunity.
2. The user starts a `JobApplication` in `Interested` or `Applied`.
3. Metadata such as follow-up date, waiting state, contact, resume version, and notes are stored on the application.
4. Every meaningful workflow event is appended as an `ApplicationActivity`.
5. Stage changes create `StageChanged` activities automatically.
6. `/applications` projects a tracker-centric read model sorted by overdue follow-up, then most recent activity.

## Extraction Flow

1. The user pastes raw posting text and optionally provides a source URL.
2. `IExtractJobPostingService` validates the raw text and delegates to `IJobPostingExtractionProvider`.
3. `CompositeJobPostingExtractionProvider` runs deterministic extraction first.
4. Weak fields are selected from the deterministic result based on configurable confidence thresholds.
5. If enabled and available, `LlmJobPostingExtractionProvider` is asked only for those weak fields.
6. Results are merged conservatively so deterministic high-confidence values are preserved.
7. A scoped workflow-state service keeps the draft proposal between `/opportunities/new` and `/opportunities/new/review`.
8. The user edits the proposed values and confirms submission.
9. The application validates the confirmed values, detects duplicates, creates the `Opportunity`, and appends a deterministic evaluation.

For URL ingestion, the first step becomes:

1. The user submits a public job URL.
2. Safe retrieval produces a `WebPageDocument`.
3. Structured JSON-LD or readable HTML extraction produces cleaned posting text.
4. The existing extraction-provider chain runs on that cleaned text.
5. The same user-review and confirmation flow continues unchanged.

## Extraction Provider Chain

The provider chain is documented in [future-extraction-provider-chain.md](/D:/Personal/Career%20Intelligence/docs/future-extraction-provider-chain.md):

- Deterministic extraction
- Weak-field selection
- Optional LLM fallback
- Conservative merge
- User confirmation

## AI Status And Health Checks

- `IAiExtractionSettingsService` projects the current read-only AI configuration into a UI-safe DTO.
- `AiExtractionConfigurationRules` determines whether AI is `Disabled`, `Misconfigured`, or `Configured` before any provider call is attempted.
- `IAiProviderHealthCheck` runs a minimal connectivity test against the configured provider and returns safe status text such as `Available` or `Unavailable`.
- Health checks never reuse job-posting content and never expose credential values.
- The OpenAI bridge uses `OpenAI.Chat.ChatClient(...).AsIChatClient()` in Infrastructure so Application remains provider-neutral and no local `OPENAI001` suppression is needed in the web host.

## Structured And Readable Content Extraction

- JSON-LD `application/ld+json` blocks are inspected first for schema.org `JobPosting` objects.
- Structured job data is normalized into readable posting text rather than bypassing the existing extraction workflow.
- Invalid JSON-LD blocks are ignored with safe warnings instead of failing ingestion immediately.
- When usable structured data is absent, HTML extraction prefers `<main>`, `<article>`, and job-like containers, then strips obvious site chrome and preserves headings, paragraphs, and list items.
- Challenge pages, login-gated pages, and likely JavaScript-only shells are mapped to safe user-facing fallback results instead of stack traces or raw response output.
