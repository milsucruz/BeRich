# Spec 05: Investments

**Status:** awaiting approval · **Depends on:** stage 2; the emergency fund requires part D of stage 3 · **Rules:** I1 to I12

## Goal
Know what is in the portfolio, what it cost, what it is worth and the total net worth.

## Scope
**Includes:** assets, opening position, buy, sell, split, income, manual quotes, portfolio and net worth.

**Does not include:** orders, taxes, recommendations, automatic quotes, assets in other currencies and custody transfers between brokerages.

## Requirements

### Trades
- **5.1.** Brokerage accounts become available in this stage. "Holdings" (asset cost), "Investment result" and "Asset income" are system records.
- **5.2.** A portfolio that already exists is registered as an opening position, with quantity and total cost. No account changes.
- **5.3.** Each operation posts like this:

| Operation | Entries |
|---|---|
| Opening position | Holdings + · Opening balance − |
| Buy | Brokerage − · Holdings + (with fees) |
| Sell with profit | Brokerage + · Holdings − (cost) · Investment result − |
| Sell with loss | Brokerage + · Holdings − (cost) · Investment result + |
| Income | Brokerage + · Asset income − (net) |
| Amortization | Brokerage + · Holdings − · Investment result − (only what exceeds the cost) |
| Split | None |

- **5.4.** Amounts are rounded to cents; half a cent goes away from zero. Quantity and unit price keep up to 10 decimal places.
- **5.5.** Trades of the same asset and brokerage are processed one at a time.
- **5.6.** Undoing a trade reverses its transaction and recomputes the position.
- **5.7.** An opening position is only accepted as the first trade of the asset at the brokerage.

### Reference example
This calculation is the main test of the stage:

| # | Trade | Quantity | Total cost | Average price | Result |
|---|---|---|---|---|---|
| 1 | Buy 10 × R$ 20 + R$ 5 fee | 10 | R$ 205.00 | R$ 20.50 | |
| 2 | Buy 10 × R$ 30 + R$ 5 fee | 20 | R$ 510.00 | R$ 25.50 | |
| 3 | Sell 5 × R$ 40 − R$ 2 fee | 15 | R$ 382.50 | R$ 25.50 | + R$ 70.50 |
| 4 | Split 1 to 2 | 30 | R$ 382.50 | R$ 12.75 | |
| 5 | Sell 30 × R$ 10, no fee | 0 | R$ 0.00 | | − R$ 82.50 |

### Portfolio and net worth
- **5.8.** A quote is set per asset and date. Setting the same date again replaces the value.
- **5.9.** A quote older than 30 days is flagged as old.
- **5.10.** Net worth shows separately: cash, benefits, receivable, investments and credit cards. Future card installments are informative only.
- **5.11.** An asset flagged as emergency fund counts towards it at market value.
- **5.12.** The monthly report gets a separate line for investment result. Asset income is income.
- **5.13.** Until stage 7, net worth states that it does not subtract debts.

## Contracts

Routes: `/assets`, `/assets/{id}`, `/assets/{id}/quotes/{date}`, `/trades`, `/trades/{id}/void`, `/asset-incomes`, `/asset-incomes/{id}/void`, `/portfolio` and `/net-worth`.

`POST /trades`
```json
{
  "assetId": "0194…",
  "accountId": "0194…",
  "type": "buy",
  "tradedOn": "2027-01-10",
  "quantity": 10,
  "unitPrice": 20.00,
  "fees": 5.00
}
```
`opening` uses `quantity` and `totalCost`. `split` uses `splitFactor`: 2 for a 1-to-2 split; 0.1 for a 10-to-1 reverse split.

`GET /net-worth`
```json
{
  "asOf": "2027-01-31",
  "cash": 8000.00,
  "benefits": 310.00,
  "receivable": 500.00,
  "investments": 12000.00,
  "creditCards": -900.00,
  "total": 19910.00,
  "includesDebts": false
}
```

| `code` | Status | When |
|---|---|---|
| `trade.insufficient_quantity` | 422 | Selling more than the position |
| `trade.out_of_order` | 422 | Date before the latest trade |
| `trade.future_date` | 422 | Future date |
| `trade.not_last` | 409 | Undoing a trade that is not the latest |
| `trade.opening_not_first` | 422 | Opening position after another trade |
| `income.no_position` | 422 | Amortization without a position |
| `asset.symbol_taken` | 409 | Symbol already registered |

## Acceptance criteria

| # | Given | When | Then |
|---|---|---|---|
| 1 | The reference example | I record the five trades | Every value in the table matches |
| 2 | A brokerage account with R$ 1,000 | I register an opening position of R$ 5,000 | The brokerage account still has R$ 1,000 |
| 3 | 10 units | I sell 11 | I get `trade.insufficient_quantity` |
| 4 | The same asset at two brokerages | I sell at one | The other position does not change |
| 5 | A trade on Jan 10 | I record another on Jan 9 | I get `trade.out_of_order` |
| 6 | Two simultaneous sales of the whole position | I send both | Only one is accepted |
| 7 | Income of R$ 100 with R$ 15 tax | I record it | Income of R$ 85; gross and tax are kept |
| 8 | A cost of R$ 50 | I receive an amortization of R$ 60 | Zero cost and R$ 10 of result |
| 9 | An asset without a quote | I open the portfolio | It shows the cost, with a notice |
| 10 | A bought asset | I open the month | It is not shown as an expense |
| 11 | The `/net-worth` example | I check it | The total is the sum of its parts |
| 12 | A portfolio with several trades | I compare the balances | "Holdings" equals the cost of the positions |

## Build order
1. `AssetPosition` with the reference example, in the domain only.
2. Assets, tables and brokerage accounts.
3. Opening position, buy, sell, split and undo.
4. Income.
5. Quotes, portfolio and net worth.

## Done when
The 12 criteria pass, and I1 to I12 have at least one test each.
