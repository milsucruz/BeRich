# Spec 07: Debts

**Status:** awaiting approval · **Depends on:** stages 3 to 5; the AI tool requires stage 6 · **Rules:** E16 to E20

## Goal
Record what the user owes and show the real net worth. It can come after the frontend.

## Scope
**Includes:** new and pre-existing debts, payments, and their effect on net worth, the report and the emergency fund.

**Does not include:** SAC, Price, monetary correction, renegotiation and debt forgiven by the creditor. Card statements are already handled in Spending.

## Requirements

- **7.1.** One system account, "Payable", holds the debts. "Interest paid" is a system expense category, not essential, so it is not counted twice in the emergency fund.
- **7.2.** Each operation posts like this:

| Operation | Entries |
|---|---|
| New, R$ 5,000 into the account | Account +5,000 · Payable −5,000 |
| Pre-existing or financing, R$ 20,000 outstanding | Opening balance +20,000 · Payable −20,000 |
| R$ 500 installment, R$ 50 of it interest | Account −500 · Payable +450 · Interest paid +50 |

- **7.3.** A new debt dated before the account opening must be registered as pre-existing.
- **7.4.** Dates cannot be in the future. A payment cannot be before the latest active payment or, for a pre-existing debt, before the registration.
- **7.5.** Principal or interest can be zero, but not both.
- **7.6.** `remainingInstallments` is the number given at registration. The value shown subtracts the active payments that have principal.
- **7.7.** Only the latest payment can be undone. A debt can only be undone without active payments.
- **7.8.** Payments of the same debt are processed one at a time.
- **7.9.** The debt is settled when its principal reaches zero.
- **7.10.** The monthly report gets `debtPrincipalPaid`, separate from expenses.
- **7.11.** Net worth now includes `debts`, and `includesDebts` becomes `true`.
- **7.12.** The emergency fund adds the monthly installment of active debts. Without an installment amount, it warns that the cost may be incomplete.
- **7.13.** The AI gets the `get_open_debts` read tool, with its own view and a masked creditor. The evaluations run again.

## Contracts

Routes: `/debts`, `/debts/{id}`, `/debts/{id}/payments`, `/debts/{id}/payments/{paymentId}/void` and `/debts/{id}/void`.

`POST /debts`
```json
{
  "creditor": "Bank",
  "origin": "existing",
  "principal": 20000.00,
  "contractedOn": "2025-06-10",
  "installmentAmount": 500.00,
  "dueDay": 10,
  "remainingInstallments": 48
}
```

`POST /debts/{id}/payments`
```json
{ "accountId": "0194…", "paidOn": "2027-01-10", "principalPart": 450.00, "interestPart": 50.00 }
```

| `code` | Status | When |
|---|---|---|
| `debt.must_be_existing` | 422 | Date before the account opening |
| `debt.account_not_allowed` | 422 | Pre-existing debt with `accountId` |
| `debt.future_date` | 422 | Future date |
| `debt.principal_exceeds_balance` | 422 | Principal above the outstanding balance |
| `debt.payment_out_of_order` | 422 | Date not allowed by 7.4 |
| `debt.not_last_payment` | 409 | Undoing a payment that is not the latest |
| `debt.has_payments` | 409 | Undoing a debt with payments |

## Acceptance criteria

| # | Given | When | Then |
|---|---|---|---|
| 1 | An account with R$ 1,000 | I borrow R$ 5,000 | Account with R$ 6,000, no income and the same net worth |
| 2 | An account with R$ 1,000 | I register a pre-existing debt of R$ 20,000 | The account does not change; net worth drops R$ 20,000 |
| 3 | That pre-existing debt | I pay R$ 500, R$ 50 of it interest | R$ 50 expense and an outstanding balance of R$ 19,550 |
| 4 | An outstanding balance of R$ 100 | I pay R$ 120 of principal | I get `debt.principal_exceeds_balance` |
| 5 | Two payments | I undo the first | I get `debt.not_last_payment` |
| 6 | An essential cost of R$ 3,000 | I have an active debt with a R$ 500 installment | The emergency fund cost is R$ 3,500 |
| 7 | A settled debt | I check the emergency fund | Its installment no longer counts |
| 8 | A random sequence of valid operations | I compare the balances | "Payable" equals the outstanding principal |

## Build order
1. `Debt` in the domain.
2. Tables and routes.
3. Net worth, report and emergency fund.
4. AI tool and evaluations.

## Done when
The 8 criteria pass, and the incomplete net worth notice no longer exists.
