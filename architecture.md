# Career Intelligence Architecture

Career Intelligence keeps extraction deterministic-first and confirmation user-driven.

## URL Ingestion Flow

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

## Design Notes

- Page metadata is proposed, not trusted.
- Semantic boundaries are preserved before whitespace normalization.
- `WorkArrangement` and `EmploymentType` are separate fields.
- Compensation text, minimum amount, maximum amount, and currency can have different confidence levels.
- UI chrome and posting telemetry are filtered before structured extraction.
- AI may fill weak fields, but it does not overwrite strong metadata automatically.
- User confirmation remains authoritative over every extracted value.

## Evaluation Model

- The deterministic evaluator now persists both `ObservedScore` and `PotentialScore`.
- `ObservedScore` reflects only confirmed evidence.
- `PotentialScore` is an upper bound if currently missing categories later turn favorable.
- `EvidenceCompletenessPercent` measures how much structured evidence was actually available.
- `CompletenessStatus` maps percentage thresholds to `Incomplete`, `PartiallyComplete`, `SubstantiallyComplete`, and `Complete`.
- Legacy evaluations keep their original version and use `CompletenessStatus.Unknown` rather than being silently treated as fully measured.

## Tracking Model

```text
Opportunity
    |
    +-- JobEvaluation history
    |
    +-- optional JobApplication
              |
              +-- append-only ApplicationActivity timeline
```

- `Opportunity` remains the discovered posting plus normalized extracted content.
- `JobApplication` is a separate aggregate for stage, dates, notes, contact, and reminders.
- `ApplicationActivity` is append-only and ordered newest-first in the UI.
- Metadata edits do not rewrite timeline history.
- Stage changes create timeline entries automatically.

## Recommendation Rules

- Unknown evidence is not treated as negative evidence.
- Confirmed hard exclusions still force `Skip`.
- High observed fit can still become `Review - provisional` when remote eligibility, location eligibility, or compensation confirmation is missing.
- Missing critical evidence is surfaced separately so the user can confirm it without losing the rest of the evaluation context.
