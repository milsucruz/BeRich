# Spec 02: Spending core

**Status:** in progress · **Depends on:** stage 1 · **Rules:** G1 to G6 and G20 to G22

## Goal
Record money in and out, including meal benefits, and see the result of the month.

## Scope
**Includes:** ledger, accounts, categories, transactions, reversals and the monthly report.

**Does not include:** credit card, installments, budget, recurring items and import (stage 3).

## Requirements

### Ledger
- ✅ **2.1.** A `Transaction` can only be created with at least two entries that add up to zero. Each entry points to an account or a category, never both, and its amount is not zero. The database checks the sum again on commit.
- **2.2.** The domain sets the signs:

| Kind | Account | Counterpart |
|---|---|---|
| Expense | − | + expense category |
| Income | + | − income category |
| Refund | + | − expense category |
| Transfer | − source | + destination |
| Opening | same sign as the balance | opposite sign, opening balance system category |
| Reversal | every entry of the original with the opposite sign, on the same date | |

The amount informed is always greater than zero, and a transfer requires two different accounts.

- ✅ **2.3.** `Money` can be negative or zero. It accepts up to two decimal places, ignoring trailing zeros, and rejects more, without rounding. It also rejects values that do not fit in `numeric(19,2)`.
- **2.4.** `ILedger` offers posting and reversing. It is the only entry point for other areas.

### Accounts
- **2.5.** Types accepted in this stage: checking, savings, cash and benefit.
- **2.6.** An account is created with an opening date and an opening balance, which can be zero or negative. Transactions before the opening are rejected. A zero opening balance creates no transaction.
- **2.7.** Correcting the opening balance reverses the old entry and creates another on the same date.
- **2.8.** Negative balances are allowed and flagged.
- **2.9.** An account can only be archived with a zero balance and no future entries.

### Categories
- **2.10.** Initial categories. Expenses: Food, Housing, Transport, Health, Education, Leisure, Subscriptions and Other. Income: Salary, Benefits and Other.
- **2.11.** Food, Housing, Transport and Health start as essential. Only Food starts as eligible for benefits.
- **2.12.** There is at most one level of subcategory, of the same kind as its parent.
- **2.13.** An archived category stays in reports but accepts no new entries.

### Transactions
- **2.14.** An expense can be split across several categories.
- **2.15.** A transaction can only be reversed once, and a reversal cannot be reversed.
- **2.16.** `PATCH` requires `version`. An old version causes a conflict.
- **2.17.** List filters: period, account, category, kind and description text.

## Contracts

Routes: `/accounts`, `/accounts/{id}`, `/accounts/{id}/opening-balance`, `/categories`, `/categories/{id}`, `/transactions`, `/transactions/{id}`, `/transactions/{id}/reversal` and `/reports/monthly/{month}`.

`POST /accounts`
```json
{ "name": "VR", "type": "benefit", "openedOn": "2027-01-01", "openingBalance": 350.00 }
```

`POST /transactions`, transfer
```json
{
  "kind": "transfer",
  "occurredOn": "2027-01-10",
  "description": "Set money aside",
  "accountId": "0194…",
  "toAccountId": "0194…",
  "amount": 500.00
}
```

`GET /reports/monthly/2027-01`
```json
{
  "income": 5000.00,
  "benefitIncome": 800.00,
  "expenses": 3240.00,
  "expensesPaidWithBenefit": 640.00,
  "result": 2400.00,
  "byCategory": [{ "categoryId": "0194…", "name": "Food", "amount": 1100.00 }]
}
```

`result` = income without benefits − expenses not paid with benefits. The `/accounts` response also has `freeBalance` and `benefitBalance`.

| `code` | Status | When |
|---|---|---|
| `transaction.before_account_opening` | 422 | Date before the opening |
| `transaction.already_reversed` | 409 | Second reversal |
| `transaction.not_reversible` | 422 | Attempt to reverse a reversal |
| `transaction.owned_by_module` | 409 | Created by Investments or Lending |
| `category.kind_mismatch` | 422 | Incompatible category kind |
| `category.archived` | 422 | Archived category |
| `benefit.category_not_allowed` | 422 | Category not eligible for VA/VR |
| `benefit.transfer_not_allowed` | 422 | Transfer with a benefit account |
| `account.not_empty` | 422 | Archiving an account with balance or future entries |
| `concurrency.conflict` | 409 | Outdated `version` |
| `money.too_many_decimals` | 422 | More than two decimal places |
| `money.out_of_range` | 422 | Value does not fit in `numeric(19,2)` |
| `transaction.invalid_amount` | 422 | Amount zero or negative |
| `transaction.same_account` | 422 | Transfer to the same account |

## Code conventions

- **2.18.** Responses never return a bare enum. Each one is an `EnumValue`, such as `{ "value": "expense", "label": "Expense" }`. `value` is the stable code that requests also send, and requests send only that string. The domain keeps plain enums; the mapping to `value` and `label` is explicit, so renaming a C# member never changes the contract.
- **2.19.** Local variables are declared with their explicit type. `var` is not used.
- **2.20.** Every asynchronous method that does I/O receives a `CancellationToken` as its last parameter and passes it on. Work that must finish even if the client gives up, such as auditing a sign-in attempt, does not use the request token.
- **2.21.** Entities have no public setters. State is private to set, collections are exposed as read-only, and changes go through methods that apply the rules.
- **2.22.** An entity is created through a constructor or factory that receives everything it requires and leaves it valid. A parameterless constructor is private and exists only for EF Core.
- **2.23.** A method or constructor takes at most four parameters, not counting the `CancellationToken`. From five on, they are grouped in a class: a `Command` for the input of a use case, or a record named after what it holds in the domain. Endpoint handlers, constructors filled by dependency injection, generated logging methods and the grouping records themselves are exempt.
- **2.24.** Names are written in full, without abbreviations. Established names, such as `Id`, `Http`, `Csrf`, `Ofx`, `Csv` and the terms of the glossary, are allowed.

## Acceptance criteria

| # | Given | When | Then |
|---|---|---|---|
| 1 | An account with R$ 1,000 | I spend R$ 100 | Balance of R$ 900 and R$ 100 of expenses in the month |
| 2 | Two accounts | I transfer R$ 500 | Balances change; income and expenses do not |
| 3 | An expense of R$ 100 | I get a R$ 30 refund | The category shows R$ 70 |
| 4 | An expense in January | I reverse it in March | January goes back to its previous value; March does not change |
| 5 | An expense with a future date | I check the balance | Today's balance does not change |
| 6 | VR with R$ 350 | I spend R$ 40 on Food | VR has R$ 310; checking does not change |
| 7 | VR | I spend on Leisure | I get `benefit.category_not_allowed` |
| 8 | VR | I transfer to checking | I get `benefit.transfer_not_allowed` |
| 9 | VR credit and salary | I open the month | They are shown separately |
| 10 | An opening balance of R$ 1,000 | I open the month | It is not shown as income |
| ✅ 11 | Entries that do not add up to zero | I write them straight to the database | The database refuses on commit |
| ✅ 12 | Connected as `berich_app` | I change the amount of an entry | The database refuses |
| 13 | A recorded expense | I change its category | The report changes, and the audit log keeps before and after |
| 14 | Two `PATCH` requests with the same version | I send both | The second gets `409` |

## Build order
1. ✅ `Money`, `Transaction` and `Entry`, with unit tests.
2. ✅ Tables, sum check in the database and permissions.
3. Accounts and categories.
4. Transactions, reversals and `ILedger`.
5. Monthly report.

## Done when
The 14 criteria pass in automated tests, and G1 to G6 and G20 to G22 have at least one test each. The code of this stage follows the code conventions (2.18 to 2.24).
