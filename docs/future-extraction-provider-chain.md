# Future Extraction Provider Chain

This slice intentionally stops at deterministic extraction plus user confirmation.

Planned future provider chain:

```text
Deterministic extraction
        ↓
Optional LLM fallback
        ↓
User confirmation
```

Design intent:

- deterministic extraction remains the first pass because it is cheap, explainable, and testable
- an eventual LLM fallback may fill in gaps only when deterministic rules are missing or low confidence
- user confirmation remains authoritative even if future extraction providers disagree

This repository does not currently implement the LLM fallback stage.
