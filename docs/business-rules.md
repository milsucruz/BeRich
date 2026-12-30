# Business rules

Rule codes are stable identifiers: **G** for ledger and spending, **I** for investments, **E** for lending and debts.

## Common ground: the ledger

Every movement is a transaction with two or more entries. Each entry points to an account **or** a category. Positive amounts go in; negative amounts go out. The sum is always zero.

| Example | Entries |
|---|---|
| Groceries, R$ 100 | Checking −100 · Food +100 |
| Salary, R$ 5,000 | Checking +5,000 · Salary −5,000 |
| Paying the card statement, R$ 800 | Checking −800 · Credit card +800 |
| Lending R$ 500 | Checking −500 · Receivable +500 |
| Lunch paid with VR, R$ 40 | VR −40 · Food +40 |
| Restaurant, R$ 200, half owed by a friend | Checking −200 · Food +100 · Receivable +100 |
| Debt installment, R$ 500 | Checking −500 · Payable +450 · Interest +50 |
| Pre-existing loan, R$ 300 outstanding | Receivable +300 · Opening balance −300 |

The user never sees these signs. They enter an expense, income, refund or transfer.

## 1. Spending

**Transactions**
- **G1.** An account balance is the sum of its entries dated up to today. Future entries only appear in projections.
- **G2.** Amount, account and date are never edited. A correction is a reversal with the same date as the original.
- **G3.** Description, notes and category can be edited. The change is audited.
- **G4.** A transfer is neither income nor an expense.
- **G5.** The opening balance uses a system category that is left out of reports.
- **G6.** A transaction created by Investments or Lending can only be undone by the area that created it.

**Credit card and installments**
- **G7.** A purchase on or after the closing day goes to the next statement. The user can pick another statement when recording it.
- **G8.** A statement is identified by its due month.
- **G9.** An installment purchase creates one transaction per installment, one per month. Each installment is an expense in its own month.
- **G10.** Leftover cents from the split go to the first installment.
- **G11.** The used limit includes future installments. Paying the statement is a transfer.

**Recurring items and budget**
- **G12.** A recurring rule creates pending occurrences. They only become transactions when confirmed or linked to an imported item.
- **G13.** There is at most one budget per category and month. Usage is expenses minus refunds.

**Import**
- **G14.** An import always goes through review before any transaction is saved.
- **G15.** OFX duplicate key: bank identifier + date + amount.
- **G16.** CSV duplicate key: date + amount + normalized description + order among identical lines in the file. Two identical coffees on the same day are therefore kept.
- **G17.** An existing transaction with the same account and amount, up to 3 days apart, is shown as a possible duplicate. The user chooses to link, create or ignore.
- **G18.** Category suggestions come from the user's rules first, then from the AI.

**Savings insights**
- **G19.** The system points out subscriptions, increases in recurring charges and categories 20% above the average of the previous three months. Without three months of history there is no comparison.

**Meal benefits (VA and VR)**
- **G20.** VA and VR are accounts of their own, of type benefit. The expense goes to its category as usual but does not touch the checking account.
- **G21.** The monthly benefit credit is income, shown apart from salary. Its balance is shown apart from free money and cannot be transferred to other accounts. Another person's share of a shared expense (E13) is the only exception.
- **G22.** Only categories flagged as eligible can be paid with a benefit. Food is flagged by default.

**Emergency fund**
- **G23.** The system suggests two targets: 6 and 12 times the essential monthly cost.
- **G24.** The essential cost is the average spent on essential categories over the last 6 full months. With less than 3 months of history, the user provides the amount. Food paid with VA/VR counts, because the benefit may end together with the job. Essential annual expenses leave the average and count as 1/12 of their amount.
- **G25.** The amount already saved only includes accounts and assets flagged as emergency fund. VA, VR and receivables never count. The system shows months covered, how much is missing and the time to get there at the stated monthly contribution.

**Annual expenses**
- **G26.** IPVA, IPTU, insurance and enrollment fees are yearly recurring rules. The system shows how much to set aside each month until the due date.
- **G27.** The monthly amount is the total divided by the months between the registration, or the last due date, and the next one. The minimum is one month.
- **G28.** This amount is a plan: it creates no transaction and is not an expense. The expense only exists when it is paid.

## 2. Investments

- **I1.** Buying: money leaves the brokerage account and cost goes into "Holdings". Fees are part of the cost.
- **I2.** The average price is weighted and changes when buying, not when selling.
- **I3.** Selling: the difference between the net amount and the average cost becomes realized profit or loss, shown apart from the month's income.
- **I4.** It is not possible to sell more than the position held at the same brokerage.
- **I5.** When a position reaches zero, its remaining cost is fully written off, cents included.
- **I6.** A trade cannot be dated before the latest trade of the same asset at the same brokerage. To correct one, the most recent are undone first. Amortization follows the same rule, and future dates are rejected.
- **I7.** Splits and reverse splits change the quantity and keep the total cost.
- **I8.** Asset income is recorded at its net amount. Gross amount and tax are kept.
- **I9.** Amortization reduces the cost of the position. Anything above the cost becomes realized profit.
- **I10.** Market value uses the latest quote and shows its date. Without a quote, it uses the cost and says so.
- **I11.** Net worth = the sum of account balances, with asset cost replaced by market value.
- **I12.** A portfolio that already exists is registered as an opening position, with quantity and total cost. No account changes; the counterpart is "Opening balance".

Out of scope: placing orders, tax calculation, and buy or sell recommendations.

## 3. Lending

- **E1.** Lending is a transfer to "Receivable", not an expense. The exception is a pre-existing loan (E11).
- **E2.** Every loan has a person, an amount, a date and at least one installment. Loan and payment dates cannot be in the future.
- **E3.** Interest is optional and entered as an agreed total, split across the installments.
- **E4.** A payment settles the oldest installment first; within it, interest before principal.
- **E5.** Partial payments are accepted. Payments above the outstanding balance are rejected.
- **E6.** Principal received goes back to the account. Only interest counts as income.
- **E7.** Forgiving a loan writes off the remaining principal as a loss and waives the remaining interest.
- **E8.** The status is computed: open, overdue, paid or forgiven.
- **E9.** Only the latest payment can be undone. A loan can only be undone when it has no active payments.
- **E10.** The "Receivable" balance always equals the outstanding principal of all loans.
- **E11.** A pre-existing loan is registered with the principal still outstanding. It only increases "Receivable", against "Opening balance"; no account changes. The original date is kept, and the entry uses the registration date.
- **E12.** Later payments of a pre-existing loan go into the account as usual. If the loan date is earlier than the opening of the chosen account, the system requires registering it as pre-existing, so the money is not subtracted twice.

**Shared expenses**
- **E13.** The user enters the total, the account and each person's share. Only the user's own share is an expense and uses the budget; the rest goes to "Receivable".
- **E14.** Each person's share becomes an interest-free loan with one installment and an agreed date. Payments and write-offs follow the usual rules.
- **E15.** Shares cannot exceed the total. The expense is undone as a whole, and only if nobody has paid. Installment purchases cannot be shared in the first version.

**The user's debts**
- **E16.** Borrowed money goes into the account and increases "Payable". It is not income.
- **E17.** A pre-existing debt, or the financing of a purchase, is registered with its outstanding principal. It only increases "Payable"; no account changes.
- **E18.** When paying, the user enters principal and interest according to the contract. Only interest is an expense; principal is reported as debt reduction. There is no SAC or Price calculation.
- **E19.** Principal paid cannot exceed the outstanding balance. The "Payable" balance always equals the outstanding principal of all debts.
- **E20.** Debts reduce net worth. The monthly installment of active debts is part of the essential cost used by the emergency fund.
