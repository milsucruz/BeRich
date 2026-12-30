# Database

PostgreSQL, with one schema per area and an `app` schema for what is shared.

**Conventions**
- Names in `snake_case`; key `id uuid` (v7) unless stated otherwise.
- Money in `numeric(19,2)`; quantity and unit price in `numeric(28,10)`.
- Financial dates in `date`; auditing in `timestamptz`.
- Main tables have `created_at`. Editable aggregates use `xmin` for concurrency.
- `?` marks an optional column.

## `spending`

| Table | Main columns | Constraints |
|---|---|---|
| `accounts` | name, type, currency, opened_on, is_emergency_reserve, is_system, archived_at? | type: checking, savings, cash, benefit, credit_card, brokerage, holdings, receivable, payable; currency = BRL; benefit, credit_card, receivable and payable cannot be a reserve |
| `credit_cards` | **account_id** (PK), limit_amount, closing_day, due_day | Days 1 to 31, adjusted to the end of the month |
| `categories` | name, kind, parent_id?, is_essential, accepts_benefit, is_system, archived_at? | kind: expense, income, investment_result, equity |
| `transactions` | occurred_on, description, notes?, kind, source, reverses_transaction_id?, installment_plan_id?, installment_number? | reverses_transaction_id unique; (plan, number) unique among non-reversals |
| `entries` | transaction_id, account_id?, category_id?, amount, statement_month? | Account or category, never both; amount ≠ 0 |
| `installment_plans` | account_id, description, total_amount, installments, purchased_on | installments ≥ 2 |
| `recurring_rules` | description, kind, amount, account_id, category_id, frequency, starts_on, ends_on?, is_active | frequency: weekly, monthly, yearly |
| `recurring_occurrences` | rule_id, due_on, status, transaction_id? | (rule_id, due_on) unique |
| `budgets` | category_id, month, limit_amount | (category_id, month) unique; month stored as day 1 |
| `emergency_fund_settings` | manual_monthly_cost?, monthly_contribution? | A single row |
| `category_rules` | pattern, category_id, priority | |
| `import_batches` | account_id, file_name, file_hash, format, csv_mapping (jsonb)?, status | format: ofx, csv; status: review, confirmed, discarded |
| `import_items` | batch_id, account_id, occurred_on, amount, description, dedupe_key, status, suggested_category_id?, category_id?, counter_account_id?, possible_transaction_id?, transaction_id? | (account_id, dedupe_key) unique for imported, linked or ignored items |

- `transactions.kind`: expense, income, refund, transfer, opening, reversal, investment, loan, shared_expense, debt.
- `transactions.source`: manual, import, recurrence, investments, lending.
- `import_items.status`: pending, duplicate, imported, linked, ignored.
- The zero sum is validated by the domain and by a constraint trigger deferred until commit.
- Statements have no table: they are the sum of the card's entries by `statement_month`.

## `investments`

| Table | Main columns | Constraints |
|---|---|---|
| `assets` | symbol, name, class, is_emergency_reserve | symbol unique; class: stock, reit, etf, treasury, fixed_income, fund, crypto |
| `trades` | asset_id, account_id, type, traded_on, sequence, quantity?, unit_price?, fees, total_cost?, split_factor?, transaction_id?, voided_at? | type: opening, buy, sell, split; opening requires total_cost; split requires a factor and has no transaction |
| `asset_incomes` | asset_id, account_id, type, paid_on, sequence?, gross_amount, tax_amount, transaction_id, voided_at? | type: dividend, interest_on_equity, yield, interest, amortization; sequence is required for amortization |
| `quotes` | **asset_id, quoted_on** (PK), price, source | price ≥ 0 |

Positions are not stored. They are rebuilt from `trades` and amortizations, in date order.

## `lending`

| Table | Main columns | Constraints |
|---|---|---|
| `people` | name, contact?, notes?, archived_at? | |
| `loans` | person_id, origin, shared_expense_id?, principal, interest_total, lent_on, notes?, transaction_id, voided_at? | origin: new, existing, shared_expense; principal > 0; interest_total ≥ 0 |
| `shared_expenses` | transaction_id, total_amount, voided_at? | transaction_id unique; the loans of a split use the same transaction |
| `loan_installments` | loan_id, number, due_on, principal_due, interest_due | (loan_id, number) unique |
| `loan_payments` | loan_id, kind, paid_on, principal_part, interest_part, transaction_id, voided_at? | kind: payment, write_off; a write-off has zero interest |
| `debts` | creditor, origin, principal, contracted_on, installment_amount?, due_day?, remaining_installments?, transaction_id, voided_at? | origin: new, existing; principal > 0 |
| `debt_payments` | debt_id, paid_on, principal_part, interest_part, transaction_id, voided_at? | Parts ≥ 0, with a sum above zero |

## `app`

| Table | Main columns |
|---|---|
| ASP.NET Core Identity tables, without roles | `users`, `user_claims`, `user_logins`, `user_tokens`: hashed password, lockout, 2FA key; at most one row in `users` |
| `ai_settings` | chat_enabled, categorization_enabled, receipts_enabled, consented_at?, daily_token_limit |
| `ai_conversations` | title, aliases (jsonb), created_at, expires_at |
| `ai_messages` | conversation_id, role, content |
| `ai_calls` | conversation_id?, profile, model, prompt_version, input_tokens, output_tokens, duration_ms, status, created_at |
| `ai_tool_calls` | ai_call_id, tool, result_count, status |
| `ai_proposals` | conversation_id?, source, type, payload (jsonb), payload_hash, status, expires_at, decided_at?, result_id? |
| `idempotency_keys` | **key** (PK), endpoint, request_hash, status_code, response, created_at |
| `audit_log` | occurred_at, actor, action, entity, entity_id, changes (jsonb) |

`ai_proposals.status`: pending, confirmed, rejected, expired. `source`: chat, receipt.

The `ai` schema only contains read views for the assistant's tools, without contacts or notes.

## Relationships

```mermaid
erDiagram
  ACCOUNTS ||--o{ ENTRIES : receives
  CATEGORIES ||--o{ ENTRIES : classifies
  TRANSACTIONS ||--|{ ENTRIES : contains
  ASSETS ||--o{ TRADES : has
  TRANSACTIONS |o--o| TRADES : records
  TRANSACTIONS ||--o| ASSET_INCOMES : records
  PEOPLE ||--o{ LOANS : owe
  LOANS ||--|{ LOAN_INSTALLMENTS : splits
  LOANS ||--o{ LOAN_PAYMENTS : receives
  TRANSACTIONS ||--o{ LOANS : records
  SHARED_EXPENSES |o--o{ LOANS : splits
  TRANSACTIONS ||--o| SHARED_EXPENSES : records
  DEBTS ||--o{ DEBT_PAYMENTS : receives
  TRANSACTIONS ||--o| DEBTS : records
  TRANSACTIONS ||--o| DEBT_PAYMENTS : records
  TRANSACTIONS ||--o| LOAN_PAYMENTS : records
```

## Initial indexes

- `entries (account_id, transaction_id)`, `entries (category_id, transaction_id)` and `entries (account_id, statement_month)`
- `transactions (occurred_on desc, id)`
- `trades (asset_id, account_id, traded_on, sequence)`
- `loan_installments (due_on)`
