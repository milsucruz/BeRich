# Spec 04: Lending

**Status:** awaiting approval · **Depends on:** stage 2; sharing a card purchase requires part A of stage 3 · **Rules:** E1 to E15

## Goal
Know who owes, how much and when it is due, without mixing loans with expenses.

## Scope
**Includes:** people, new and pre-existing loans, payments, write-offs and shared expenses.

**Does not include:** the user's debts (stage 7), monthly rates, late fees and sending reminders.

## Requirements

### Entries
- **4.1.** One system account, "Receivable", holds all loans. System categories: "Interest received" and "Loan losses".
- **4.2.** Each operation posts like this:

| Operation | Entries |
|---|---|
| New, R$ 500 | Account −500 · Receivable +500 |
| Pre-existing, R$ 300 outstanding | Receivable +300 · Opening balance −300 |
| R$ 300 payment, R$ 20 of it interest | Account +300 · Receivable −280 · Interest received −20 |
| R$ 220 write-off | Receivable −220 · Loan losses +220 |
| R$ 200 dinner, half owed by someone else | Account −200 · Food +100 · Receivable +100 |

### Loans
- **4.3.** Installments are monthly, generated from their number and the first due date. Leftover cents of principal and interest go to the first.
- **4.4.** A new loan uses the date the money left. A pre-existing one keeps the original date and posts on the registration date.
- **4.5.** A payment cannot be dated before the latest active payment or before the loan. For a pre-existing loan, it cannot be before the registration either, since it would already be subtracted from the outstanding amount.
- **4.6.** Allocation example: two installments of R$ 250 + R$ 10 interest. A R$ 300 payment settles the first (R$ 260) and covers R$ 10 of interest and R$ 30 of principal of the second.
- **4.7.** Payments of the same loan are processed one at a time, with a row lock in the database.
- **4.8.** A person with an outstanding balance cannot be archived.

### Shared expenses
- **4.9.** Accepts several people and several categories. The total equals the categories plus the other people's shares.
- **4.10.** The user's own share can be zero, when they only advanced the money.
- **4.11.** It can be paid with an account, a card in a single charge or a benefit. With a benefit, categories follow G22.
- **4.12.** A write-off also prevents undoing the expense. The write-off must be undone first.

## Contracts

Routes: `/people`, `/people/{id}`, `/loans`, `/loans/{id}`, `/loans/{id}/payments`, `/loans/{id}/payments/{paymentId}/void`, `/loans/{id}/write-off`, `/loans/{id}/void`, `/shared-expenses`, `/shared-expenses/{id}` and `/shared-expenses/{id}/void`.

`POST /loans`
```json
{
  "personId": "0194…",
  "origin": "new",
  "accountId": "0194…",
  "principal": 500.00,
  "interestTotal": 20.00,
  "lentOn": "2027-01-10",
  "installments": 2,
  "firstDueOn": "2027-02-10"
}
```

`POST /shared-expenses`
```json
{
  "accountId": "0194…",
  "occurredOn": "2027-01-10",
  "description": "Restaurant",
  "totalAmount": 200.00,
  "lines": [{ "categoryId": "0194…", "amount": 100.00 }],
  "shares": [{ "personId": "0194…", "amount": 100.00, "dueOn": "2027-01-20" }]
}
```

A write-off is a `loan_payments` record and is undone through the same payments route.

| `code` | Status | When |
|---|---|---|
| `loan.must_be_existing` | 422 | Date before the account opening (E12) |
| `loan.account_not_allowed` | 422 | Pre-existing loan with `accountId` |
| `loan.future_date` | 422 | Future date |
| `loan.payment_exceeds_balance` | 422 | Payment above the outstanding balance |
| `loan.payment_out_of_order` | 422 | Date not allowed by 4.5 |
| `loan.not_last_payment` | 409 | Undoing a payment that is not the latest |
| `loan.has_payments` | 409 | Undoing a loan with payments |
| `loan.owned_by_shared_expense` | 409 | Undoing through the wrong route |
| `shared_expense.amount_mismatch` | 422 | Shares and categories do not match the total |
| `person.has_open_balance` | 422 | Archiving someone who still owes |

## Acceptance criteria

| # | Given | When | Then |
|---|---|---|---|
| 1 | An account with R$ 1,000 | I lend R$ 500 | Account with R$ 500, R$ 500 receivable and no expense |
| 2 | An account with R$ 1,000 | I register a pre-existing loan of R$ 300 | The account still has R$ 1,000; receivable goes up R$ 300 |
| 3 | That pre-existing loan | I receive R$ 100 | Account with R$ 1,100; receivable drops to R$ 200 |
| 4 | An account opened on Jan 1 | I record a new loan from December | I get `loan.must_be_existing` |
| 5 | The example in 4.6 | R$ 300 is paid | R$ 280 of principal and R$ 20 of interest |
| 6 | An outstanding balance of R$ 100 | R$ 120 is paid | I get `loan.payment_exceeds_balance` |
| 7 | An installment due yesterday | I check it | Status: overdue |
| 8 | R$ 220 of outstanding principal | I forgive it | Receivable reaches zero, and the loss is an expense |
| 9 | Two payments | I undo the first | I get `loan.not_last_payment` |
| 10 | Two simultaneous payments of the full balance | I send both | Only one is accepted |
| 11 | A R$ 200 restaurant bill, half owed by someone else | I record it | Expense and budget use R$ 100 |
| 12 | A shared expense with one share paid | I undo it | I get `loan.has_payments` |
| 13 | A random sequence of valid operations | I compare the balances | "Receivable" equals the outstanding principal |
| 14 | A transaction created by a loan | I reverse it through `/transactions` | I get `transaction.owned_by_module` |

## Build order
1. `Loan` with installments and allocation, in the domain only.
2. People and tables.
3. New and pre-existing loans, through `ILedger`.
4. Payments, write-offs and undo.
5. Shared expenses.

## Done when
The 14 criteria pass, and E1 to E15 have at least one test each.
