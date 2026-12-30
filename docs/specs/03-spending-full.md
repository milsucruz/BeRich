# Spec 03: Spending full

**Status:** awaiting approval · **Depends on:** stage 2 · **Rules:** G7 to G19 and G23 to G28

## Goal
Reduce manual entry and show where the money goes, including in the future.

## Scope
Four parts, delivered in this order: **A.** credit card; **B.** planning; **C.** import; **D.** insights.

**Does not include:** AI category suggestions (stage 6), PDF statements, bank connections and assets in the emergency fund (stage 5).

## A. Credit card and installments

- **3.1.** Creating a card requires limit, closing day and due day.
- **3.2.** The statement month is computed like this:

| Closing | Due | Purchase on | Statement |
|---|---|---|---|
| 25 | 5 | Jan 24 | February |
| 25 | 5 | Jan 25 | March |
| 5 | 12 | Jan 4 | January |
| 5 | 12 | Jan 5 | February |

- **3.3.** A day that does not exist becomes the last day of the month. Installments always count from the original date: Jan 31, Feb 28, Mar 31.
- **3.4.** R$ 100 in 3 installments gives R$ 33.34, R$ 33.33 and R$ 33.33.
- **3.5.** An ongoing installment purchase can be registered with `alreadyPaid`. Only the remaining installments are created.
- **3.6.** Cancelling the plan reverses the installments with a future date.
- **3.7.** Paying the statement is a transfer to the card. Without a month, it goes to the oldest open statement. Partial payments are accepted.
- **3.8.** Statement status: open, closed, paid or overdue.

## B. Planning

- **3.9.** A recurring rule accepts expense or income, weekly, monthly or yearly.
- **3.10.** A daily process creates the occurrences for the next 30 days. For yearly rules, the next occurrence always exists. Running it twice creates no duplicates.
- **3.11.** Pausing stops new occurrences. Changing the rule only affects the ones still pending.
- **3.12.** The budget of a parent category includes its subcategories. Expenses paid with benefits also use it.
- **3.13.** Monthly amount for an annual expense, rounded up to the cent: R$ 1,200 registered in July for January gives R$ 200 per month; in the next cycle, R$ 100.

## C. Import

- **3.14.** Limits: 5 MB and 5,000 items. An invalid file is rejected as a whole, with the line of the error when there is one.
- **3.15.** CSV needs a mapping of columns, date format, decimal separator and sign. The last one used for the account becomes the default.
- **3.16.** Each item can be created, linked to an existing transaction or ignored. With `counterAccountId`, the item becomes a transfer.
- **3.17.** A statement payment shows up in both the bank and the card files: the second item is linked to the same transaction.
- **3.18.** Items before the account opening come ignored, with a notice.
- **3.19.** Confirming requires every item to be resolved and saves everything or nothing.
- **3.20.** An item that was imported and later reversed is still a duplicate. To redo it, record it manually.
- **3.21.** A category rule uses "contains", ignoring case and accents. The lowest priority number wins. Regular expressions are not accepted.

## D. Insights

- **3.22.** Subscription: an active monthly recurring rule, or the same description for three months in a row varying by up to 10%.
- **3.23.** Increase: a recurring charge more than 5% above the previous one.
- **3.24.** Category above average: compares the last full month with the previous three. It requires a difference of 20% and at least R$ 50. Annual expenses are left out.
- **3.25.** With 3 to 5 months of history, the emergency fund uses the months available; with 6 or more, the last 6. The user's amount is only used with less than 3.
- **3.26.** Essential cost of R$ 3,000, R$ 6,000 saved and a R$ 1,000 contribution:

| Target | Total | Missing | Time |
|---|---|---|---|
| 6 months | R$ 18,000 | R$ 12,000 | 12 months |
| 12 months | R$ 36,000 | R$ 30,000 | 30 months |

## Contracts

Routes:
- A: `/accounts/{id}/statements/{month}`, `/installment-plans`, `/installment-plans/{id}/cancel`
- B: `/recurring-rules`, `/recurring-rules/{id}`, `/recurring-occurrences`, `/recurring-occurrences/{id}/confirm`, `/recurring-occurrences/{id}/skip`, `/budgets/{month}`, `/budgets/{month}/{categoryId}`, `/reports/annual-expenses`
- C: `/category-rules`, `/category-rules/{id}`, `/imports`, `/imports/{id}`, `/imports/{id}/items/{itemId}`, `/imports/{id}/confirm`, `/imports/{id}/discard`
- D: `/reports/savings`, `/emergency-fund`

`POST /installment-plans`
```json
{
  "accountId": "0194…",
  "categoryId": "0194…",
  "description": "Laptop",
  "totalAmount": 4800.00,
  "installments": 12,
  "alreadyPaid": 0,
  "purchasedOn": "2027-01-10"
}
```

`PATCH /imports/{id}/items/{itemId}`
```json
{ "action": "create", "categoryId": "0194…" }
```
`action`: `create`, `link` (requires `transactionId`) or `ignore`.

`GET /emergency-fund`
```json
{
  "monthlyCost": 3000.00,
  "source": "history",
  "saved": 6000.00,
  "monthsCovered": 2.0,
  "targets": [
    { "months": 6, "amount": 18000.00, "missing": 12000.00, "monthsToReach": 12 },
    { "months": 12, "amount": 36000.00, "missing": 30000.00, "monthsToReach": 30 }
  ]
}
```

| `code` | Status | When |
|---|---|---|
| `card.settings_required` | 422 | Card without limit or dates |
| `occurrence.already_decided` | 409 | Occurrence already confirmed or skipped |
| `import.unsupported_file` | 400 | Unrecognized format |
| `import.limit_exceeded` | 400 | Size or count above the limit |
| `import.mapping_required` | 422 | CSV without a mapping |
| `import.items_unresolved` | 422 | Items without a decision or category |
| `import.already_closed` | 409 | Import confirmed or discarded |
| `import.link_mismatch` | 422 | Linked transaction with a different account or amount |

## Acceptance criteria

| # | Given | When | Then |
|---|---|---|---|
| 1 | The four cases in 3.2 | I record the purchases | The statements match the table |
| 2 | A R$ 100 purchase in 3 installments | I record it | The installments add up to exactly R$ 100 |
| 3 | A card with a R$ 5,000 limit | I spend R$ 1,200 in 12 installments | The used limit is R$ 1,200; the month's expense, R$ 100 |
| 4 | A R$ 800 statement | I pay R$ 800 | It becomes paid, and the month's expenses do not change |
| 5 | 4 future installments | I cancel the plan | Only the future ones are reversed |
| 6 | The daily process | It runs twice | No duplicate occurrences |
| 7 | A pending recurring item | I open the report | It is not an expense yet |
| 8 | An OFX already imported | I import it again | Every item is a duplicate |
| 9 | A CSV with two identical coffees on one day | I import it | Both are kept |
| 10 | A manual R$ 50 expense on the 10th | I import R$ 50 from the 12th | It is shown as a possible duplicate |
| 11 | A statement payment in both files | I link the second | There is a single transaction |
| 12 | A failure in one item | I confirm | Nothing is saved |
| 13 | XML with an external entity | I import it | The file is rejected |
| 14 | Two months of history | I open savings insights | There is no category comparison |
| 15 | The values in 3.26 | I check the emergency fund | The result matches the table |
| 16 | A VR balance | I check the emergency fund | It is not part of the amount saved |
| 17 | IPVA paid in January | I check the emergency fund | It counts as 1/12, not in the average |

## Build order
Parts A, B, C and D. Each one can be delivered and used on its own.

## Before starting part C
Collect a real file from each bank in use and create fictional versions for the tests. Real files never go to Git.

## Done when
The 17 criteria pass, and each rule of the stage has at least one test.
