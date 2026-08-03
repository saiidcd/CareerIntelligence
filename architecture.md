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
