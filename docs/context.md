# Project context

Entry point for anyone working on the project, human or AI. It summarizes what was decided; the details live in the linked documents. If they disagree, the detailed document wins and this one must be fixed.

**Updated:** 2027-01-01 · **Status:** stage 1 done, stage 2 in progress (step 2 of 5) · **Next:** step 3 of the [stage 2 spec](specs/02-spending-core.md)

## What it is

A personal finance system with an AI assistant, for personal use and portfolio. Single user. Backend first, then a React frontend.

| Area | Includes |
|---|---|
| **Spending** | Accounts, meal benefits, credit card and installments, categories, budget, recurring items, annual expenses, OFX/CSV import, savings insights, emergency fund |
| **Investments** | Assets, trades, income, positions, net worth |
| **Lending** | Money owed to the user, shared expenses, the user's own debts |

AI is not a fourth area: it queries the other three and proposes actions on them.

## Core idea

All money goes through a single ledger. Each transaction has entries, between accounts or categories, that add up to zero. That is why lending, investing, transferring or paying a card statement never shows up as an expense.

## Technical decisions

| Topic | Decision |
|---|---|
| Platform | .NET 10, ASP.NET Core Minimal APIs, EF Core, PostgreSQL; developed on a Mac |
| Structure | One service, four layers: `Api`, `Application`, `Domain`, `Infrastructure` |
| DDD | Rich aggregates only where there are money rules; everything else is a simple entity |
| Data | One `DbContext`; schemas `spending`, `investments`, `lending` and `app` |
| Data access | Repositories only for rich aggregates; `IAppDbContext` for the rest and for reads |
| Errors | `Result` for business rules; `ProblemDetails` in the API |
| Avoid | MediatR, AutoMapper, generic repositories, domain events, Event Sourcing, microservices |
| Tests | xUnit, and a real PostgreSQL through Testcontainers |

## Rules that must not be broken

1. **The project is entirely in English:** code, routes, database, UI, seed data, logs, tests, documentation, commits and pull requests. Brazilian terms with no equivalent, listed in the glossary, keep their names.
2. The entries of a transaction add up to zero.
3. Money uses `decimal`, never `double`. The first version supports BRL only.
4. Amount, account and date are never edited; corrections are reversals.
5. `Investments` and `Lending` only move money through `ILedger`.
6. A pre-existing loan only changes "Receivable"; a pre-existing debt, only "Payable"; a pre-existing portfolio, only "Holdings".
7. Meal benefits stay apart from free money and never count towards the emergency fund.
8. The AI never writes without confirmation and never does the math.
9. Logs never contain amounts, descriptions, names or messages.

## AI

- Reads only its own views, through a restricted database user, and creates proposals that the user confirms.
- Off by default. Initial provider: Anthropic, `claude-opus-5-6`, through `IChatClient`.
- Highlights: traceable answers, receipt photos, automated evaluations and a cost dashboard.
- Some risks are accepted while the system has a single user, each with a [review point](ai-security.md#risks-accepted-for-now).

## Stages

1. Foundation → 2. Spending core → 3. Spending full → 4. Lending → 5. Investments → 6. AI → 7. Debts

Stage 7 can wait until after the frontend. Goals, cash flow forecast, automatic quotes and an MCP server come last.

**Out of scope:** investment orders, asset recommendations, tax calculation, SAC/Price amortization, other currencies and multiple users.

## Open questions

- Hosting and backup: before using real data.
- Banks and CSV formats: stage 3.
- Daily AI spending limit: stage 6.
- Stage 1 code does not yet follow all [code standards](architecture.md#code-standards): fix in its own pull request.

## Glossary

| Term | Meaning |
|---|---|
| VA / VR | *Vale-alimentação* / *vale-refeição*: employer-paid grocery and meal cards, called "meal benefits" here |
| Pix | Brazilian instant payment system |
| IPVA / IPTU | Annual vehicle tax / annual property tax |
| CPF / CNPJ | Taxpayer IDs for individuals / companies |
| SAC / Price | Common loan amortization methods |

## Where to find the details

| I need to know | Document |
|---|---|
| Layers, dependencies and standards | [Architecture](architecture.md) |
| Rules G, I and E | [Business rules](business-rules.md) |
| Tables and constraints | [Database](database.md) |
| Routes and conventions | [Endpoints](api.md) |
| Access, data and logs | [Security](security.md) |
| AI tools and evaluations | [AI assistant](ai-assistant.md) |
| Threats and controls S1 to S15 | [AI security](ai-security.md) |
| Delivery order and specs | [Roadmap](roadmap.md) |
