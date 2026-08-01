# Extraction Provider Chain

This slice implements a deterministic-first provider chain with optional AI fallback.

Provider chain:

```text
Deterministic extraction
        |
Weak-field selection
        |
Optional LLM fallback
        |
Conservative merge
        |
User confirmation
```

Design intent:

- deterministic extraction remains the first pass because it is cheap, explainable, and testable
- weak fields are selected from missing or low-confidence results, with compensation treated as a unit
- the optional LLM fallback proposes only the requested weak fields
- deterministic high-confidence values are never replaced automatically
- the merge remains conservative so AI does not appear more authoritative than deterministic evidence
- user confirmation remains authoritative even if future extraction providers disagree
- if AI is disabled, misconfigured, unavailable, or invalid, deterministic results remain usable

Principle:

```text
AI proposes; the user confirms.
```
