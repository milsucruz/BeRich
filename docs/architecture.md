# Architecture and standards

A single service with four DDD layers. Every layer is split into the same three areas.

```text
src/
  BeRich.Api/              endpoints, authentication, configuration
  BeRich.Application/      use cases, queries, external contracts
  BeRich.Domain/           aggregates, value objects, rules
  BeRich.Infrastructure/   EF Core, importers, AI, quotes
    └─ in each project: Spending/  Investments/  Lending/  Common/
tests/
  BeRich.UnitTests/
  BeRich.IntegrationTests/
  BeRich.ArchitectureTests/
```

The AI assistant is not a fourth business area. It lives in `Application/Assistant` and `Infrastructure/Assistant` and uses the use cases of the three areas.

## Dependencies

```mermaid
flowchart LR
  Api --> Application --> Domain
  Infrastructure --> Application
  Infrastructure --> Domain
  Api -. "DI registration, sign-in, server commands" .-> Infrastructure
```

- `Domain` references no other project and no external package.
- `Api` uses `Infrastructure` only to register services, for sign-in (the Identity user) and for the server commands (`db migrate`, `user …`, `/health`). Business features go through `Application`.
- `Investments` and `Lending` move money only through the `ILedger` interface, from `Application/Spending`.
- `Spending` does not know about the other two areas.
- Architecture tests fail if any of these rules is broken. Rules between areas are added when each area is created.

## Where DDD applies

Rich aggregates only where there are money rules. Everything else is a simple entity.

| Area | Rich aggregates | Simple entities |
|---|---|---|
| Spending | `Transaction` (with `Entry`), `InstallmentPlan` | `Account`, `Category`, `RecurringRule`, `Budget`, `ImportBatch` |
| Investments | `AssetPosition` (rebuilt from trades) | `Asset`, `AssetIncome`, `Quote` |
| Lending | `Loan`, `SharedExpense`, `Debt` | `Person` |

Rich aggregates have their own repository. Handlers reach simple entities through `IAppDbContext`. There are no domain events, no Event Sourcing and no separate read database.

Value objects: `Money`, `Quantity`, `StatementMonth` and typed IDs.

## Path of a request

1. The endpoint validates the format and calls the handler.
2. The handler loads the aggregate from its repository, or the simple entity through `IAppDbContext`.
3. The domain applies the rule and returns a `Result`.
4. The handler saves everything in one database transaction.

Reads do not go through aggregates. They use EF Core projections over `IAppDbContext`.

The `/auth` routes are the exception: their logic stays in the `Api` endpoints, without handlers, because it depends on `SignInManager` and the session cookie. The transaction of a sign-in attempt comes from `ISignInLock`, defined in `Application` and implemented in `Infrastructure`.

## Code standards

| Topic | Standard |
|---|---|
| Language | Everything in English, as defined in the [project context](context.md#rules-that-must-not-be-broken) |
| Names | Written in full, without abbreviations; established names such as `Id`, `Http`, `Csv` and the glossary terms are allowed |
| Variables | Explicit type; no `var` |
| Async | Methods that do I/O take a `CancellationToken` last and pass it on; work that must finish anyway, such as auditing a sign-in, does not use the request token |
| Entities | No public setters; read-only collections; created valid by a constructor or factory; parameterless constructor private, for EF Core only |
| Parameters | At most four, not counting the `CancellationToken`; from five on, a `Command` for use case input or a record in the domain. Endpoint handlers, DI constructors, generated logging methods and the grouping records are exempt |
| Enums | Never bare in a response: `EnumValue` with `value` and `label`, mapped explicitly; requests send the `value` string |
| Money | `decimal` inside `Money`; never `double` |
| Dates | `DateOnly` for financial dates; UTC for auditing; `TimeProvider` instead of `DateTime.Now` |
| "Today" | Computed in `America/Sao_Paulo` |
| IDs | GUID v7, one type per aggregate |
| Errors | `Result` for business rules; exceptions for unexpected failures; `ProblemDetails` in the API |
| Repositories | Only for rich aggregates, with specific methods; no generic repository |
| Handlers | Plain classes through DI; no MediatR or AutoMapper |
| Build | Nullable enabled, warnings as errors, `.editorconfig`, central package versions |
| Packages | `Microsoft.Extensions.*` and `Microsoft.AspNetCore.*` stay on 10.x, matching the runtime |
| Tests | xUnit on Microsoft.Testing.Platform; real PostgreSQL through Testcontainers for integration |

## Decisions

| Decision | Reason | Accepted cost |
|---|---|---|
| Single ledger | Loans and investments never look like expenses | Harder model at the start |
| DDD only where there are money rules | Simple records and reports stay simple | Two data access styles |
| `IAppDbContext` in `Application` | Avoids pass-through repositories | `Application` depends on EF Core |
| One `DbContext` | An operation and its entries are saved together | Areas share the database |
| One user per installation | Less complexity | The demo needs its own installation and database |
| BRL only in the first version | Avoids exchange rates | Dollar assets come later |
| Docker Compose locally | Runs only PostgreSQL, with no extra project | Fewer local features than Aspire |
