# Backend roadmap

A stage is only finished when tests pass, migrations apply to an empty database and OpenAPI is up to date.

| # | Stage | Delivers | Done when |
|---|---|---|---|
| 1 | **Foundation** | Four projects, PostgreSQL, sign-in, errors, auditing, CI | Sign-in works and protected routes reject anonymous access |
| 2 | **Spending core** | Accounts, meal benefits, categories, transactions, reversals, monthly report | G1 to G6 and G20 to G22 are tested, and the database enforces the zero sum |
| 3 | **Spending full** | Credit card, installments, recurring items, budget, OFX/CSV, savings insights, annual expenses, emergency fund | G7 to G19 and G23 to G28 are tested, with category suggestions from rules only; importing a file twice creates no transactions |
| 4 | **Lending** | People, new and pre-existing loans, payments, write-offs, shared expenses | E1 to E15 are tested |
| 5 | **Investments** | Assets, trades, income, manual quotes, net worth | I1 to I12 are tested against a portfolio computed by hand; flagged assets count towards the emergency fund |
| 6 | **AI** | Chat, proposals, categorization, receipts, evaluations, cost | Controls S1 to S15 are in place, CI tests pass and no attack leads to a write or an external call |
| 7 | **Debts** | New and pre-existing debts, payments, principal reduction | E16 to E20 are tested |

Stage 7 does not block the frontend and can come after it. Until then, net worth does not subtract debts, and the UI must say so.

After the backend: React frontend. Then: goals, cash flow forecast, automatic quotes and an MCP server.

## Specs

All of them are written. Before each stage starts, its spec is reread and adjusted with what was learned.

**Marking progress.** When an item of a spec is done, it gets a ✅ in front of it, in the spec itself:

- a requirement, when it is implemented and covered by a passing test: `- ✅ **B1.** …`;
- an acceptance criterion, when its automated test passes: `| ✅ 15 | … |`;
- a step of the build order, when it is closed: `✅ Done` in the table, or `1. ✅ …` in a list;
- an item of "Done when", when it holds.

An item is never marked on intention or partial work. If it stops being true, the ✅ is removed.

| Stage | Spec | Status |
|---|---|---|
| 1 | [Foundation](specs/01-foundation.md) | In progress, step 4 of 6 done |
| 2 | [Spending core](specs/02-spending-core.md) | Awaiting approval |
| 3 | [Spending full](specs/03-spending-full.md) | Awaiting approval |
| 4 | [Lending](specs/04-lending.md) | Awaiting approval |
| 5 | [Investments](specs/05-investments.md) | Awaiting approval |
| 6 | [AI](specs/06-ai.md) | Awaiting approval |
| 7 | [Debts](specs/07-debts.md) | Awaiting approval |

## Postponed decisions

| Decision | Settle by |
|---|---|
| Hosting and backup | Before using real data |
| Banks and CSV templates | Stage 3 |
| Quote provider | Automatic quotes stage |
| Daily AI spending limit | Stage 6 |
| AI risks accepted for now | According to the [review list](ai-security.md#risks-accepted-for-now) |
