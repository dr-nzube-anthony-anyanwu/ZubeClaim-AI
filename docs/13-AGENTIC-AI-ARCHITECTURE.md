# Agentic AI architecture

ZubeClaim AI | Master Blueprint v1.0 | 28 December 2026

## Agent workflow
Orchestrator uses explicit state graph: snapshot -> document extraction -> eligibility/rules -> fraud risk -> clinical documentation completeness -> structured synthesis -> human review. Analytics and settlement-assistance are separate scoped workflows. Agents do not determine eligibility or payable amount independently: invoke deterministic services for those facts. 
| Agent | Tools | Output |
|---|---|---|
| Orchestrator | enqueue scoped approved stages | workflow state, errors |
| Document | read scanned text, extractor | fields with page/quote, confidence |
| Eligibility | read eligibility result | summary with rule ids |
| Validation | read rules and item findings | checklist, missing evidence |
| Fraud risk | call versioned Python scoring | score, feature reasons, uncertainty |
| Clinical review | scoped evidence read | documentation gaps, not diagnosis |
| Settlement | read approved record and reconciliation | discrepancy suggestions only |
| Analytics | allowlisted aggregate queries | cited metric/period and scope |
As built in Phase 08, only the synthesis and analytics steps may use a language model, and the clinical review step looks only at whether documents support the claimed services. See ADR-029.
## Contract
AI finding: schema version, job/claim revision IDs (server supplied), agent/model/prompt version, typed result, evidence spans/ids, uncertainty, warnings, token/cost metrics, timestamps. Schema validate response, reject fabricated evidence; mark UNKNOWN on missing/invalid values. Human edits are separate events.
## Guardrails
No tool can approve, reject, transfer money, execute shell or arbitrary SQL, alter roles or bypass scopes. Tool calls reauthorize server-side; job scope bound to original actor and claim revision, recheck access at execution. Documents are data not instructions. Per-job default 6 LLM calls, 2 retries maximum per call, 60s total budget configurable, concurrency 2, explicit daily token/cost limit, cancellation; use deterministic tools first. Deny paid routing unless enabled with budget. Fail gracefully with manual review. No patient data sent externally in portfolio. Store redacted traces, not hidden reasoning. Test OpenRouter model support for structured output/function calls; adapter fallback to validated JSON or deterministic stub, never silent paid provider switch.
## Implementation
Use supported Microsoft Agent Framework .NET APIs behind IAgentWorkflow and model adapter; read official version-specific docs and make small proof before dependency adoption. 
https://learn.microsoft.com/en-us/agent-framework/user-guide/overview
https://openrouter.ai/docs/
