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
- The evaluator has no database dependency and produces explainable findings for every scoring decision.
- Query results are projected to DTOs before they reach the UI.
