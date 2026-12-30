# AI assistant

The AI interprets and explains. C# and the database do the math. The user confirms everything that gets saved.

## Flow

```mermaid
flowchart LR
  U[Question] --> A[Assistant]
  A --> L[Read tools]
  L --> R[Traceable answer]
  A --> P[Proposal]
  P --> C{Does the user confirm?}
  C -- yes --> H[Same handler as the API]
  C -- no --> X[Discarded]
```

## Tools

| Type | Tools |
|---|---|
| Read | `get_monthly_summary`, `search_transactions`, `get_budget_status`, `get_savings_opportunities`, `get_emergency_fund`, `get_portfolio`, `get_net_worth`, `get_open_loans` |
| Proposal | `propose_transaction`, `propose_categorization`, `propose_budget`, `propose_loan_payment`, `propose_shared_expense` |

- Each tool limits its period and number of results.
- A proposal expires after 24 hours, can only be confirmed once and is validated again on confirmation.

## Highlights

| Feature | For the user | For the recruiter |
|---|---|---|
| **Traceable answers** | Opens the transactions behind each number | Verifiable AI |
| **Receipt photo** | Becomes an expense ready to confirm | Multimodal input and structured output |
| **Automated evaluations** | More reliable answers | AI quality is measured, not assumed |
| **Cost dashboard** | Knows how much the AI spends | Observability of tokens, latency and errors |

Later: a read-only MCP server, to query the finances from other assistants.

## Evaluations
A fixed set of fictional data, covering:
- choosing the right tool;
- numbers that match the ones computed by the system;
- the right category;
- malicious instructions in imported descriptions.

Evaluations against the real model run on demand, because they cost money. Regular CI uses a simulated client.

## Integration
- `Application` defines `IAssistant`; `Infrastructure` implements it with `IChatClient`, from Microsoft.Extensions.AI.
- Initial provider: the official Anthropic SDK, model `claude-opus-5-6`, set in configuration.
- The tool loop runs in the API itself, so data and confirmations stay under our control.
- Refusals, truncated answers, timeouts and lack of credit become clear messages. The rest of the system works without AI.

## Security and privacy
- Controls are in [AI security](ai-security.md): per-task permissions, masking, limits and attack tests.
- Opus 5.6 requires the provider to retain data for 30 days. The UI says so before the feature is enabled.
- The assistant does not recommend buying or selling assets.
