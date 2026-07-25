# Architecture

## Responsibilities

- `CareerIntelligence.Domain` owns the model, validation rules, status transitions, enums, and content normalization and hashing.
- `CareerIntelligence.Application` owns use-case orchestration, deterministic evaluation, DTOs, and service contracts.
- `CareerIntelligence.Infrastructure` owns EF Core, SQLite, persistence, migrations, and seeded profile data.
- `CareerIntelligence.Web` owns the Blazor UI and user-facing interaction flow.

## Dependency Direction

- `Application -> Domain`
- `Infrastructure -> Application, Domain`
- `Web -> Application, Infrastructure`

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
- The application layer treats evaluation history as append-only; edits can add a new deterministic evaluation, but they do not overwrite prior results.
- The current evaluation is derived from the newest history item by `EvaluatedAt`, then `Id` as a deterministic tie-breaker.
- `ISystemClock` is the minimal time abstraction used by submit, edit, re-evaluation, and status changes so timestamps remain deterministic in tests.

## Extraction Flow

1. The user pastes raw posting text and optionally provides a source URL.
2. `IExtractJobPostingService` validates the raw text and delegates to `IJobPostingExtractor`.
3. `DeterministicJobPostingExtractor` produces extracted fields, confidence, and evidence.
4. A scoped workflow-state service keeps the draft proposal between `/opportunities/new` and `/opportunities/new/review`.
5. The user edits the proposed values and confirms submission.
6. The application validates the confirmed values, detects duplicates, creates the `Opportunity`, and appends a deterministic evaluation.

## Deferred Extraction Provider Chain

The intended long-term provider chain is documented in [future-extraction-provider-chain.md](/D:/Personal/Career%20Intelligence/docs/future-extraction-provider-chain.md):

- Deterministic extraction
- Optional LLM fallback
- User confirmation
