import { AccountDTO, AnnualNetRoiDTO, FundDTO, PositionDTO } from '../../shared/models';
import { balanceLines, sortCurrencies, sumBalances } from '../../shared/money';

export interface InvestmentTotals {
  currency: string;
  /** Of the open positions; null without one. */
  value: number | null;
  gain: number | null;
  roi: number | null;
  /** The money of an investments account that is not behind an open position; null for another account. */
  waiting: number | null;
}

export interface FundPositions {
  fund: FundDTO;
  positions: PositionDTO[];
}

/** The accounts with an investments card: the marked ones and those with a position. */
export function cardAccounts(
  accounts: readonly AccountDTO[],
  positions: readonly PositionDTO[],
  showArchived: boolean,
): AccountDTO[] {
  return accounts.filter(
    (a) => (showArchived || !a.isArchived) && (a.isInvestmentAccount || positions.some((p) => p.accountId === a.id)),
  );
}

export function positionValue(position: PositionDTO): number {
  return position.lastValue ?? position.openingValue.amount;
}

/** What positions of one currency are worth together with everything they have paid out. */
function returned(positions: readonly PositionDTO[]): number {
  const payouts = positions.flatMap((p) => [...p.payouts, ...p.earlierPayouts]);
  return [...positions.map(positionValue), ...payouts.map((p) => p.amount)].reduce((total, a) => total + a, 0);
}

export function gainAmount(position: PositionDTO): number {
  return returned([position]) - position.openingValue.amount;
}

/** Of positions of one currency, payouts included and before tax; null while none has an updated value or a payout. */
export function gainPercent(positions: readonly PositionDTO[]): number | null {
  if (positions.every((p) => p.lastValue === null && p.payouts.length === 0 && p.earlierPayouts.length === 0)) return null;
  const opened = positions.reduce((total, p) => total + p.openingValue.amount, 0);
  return (returned(positions) / opened - 1) * 100;
}

/** The totals of an account, one per currency. */
export function investmentTotals(
  account: AccountDTO,
  positions: readonly PositionDTO[],
  rois: readonly AnnualNetRoiDTO[],
): InvestmentTotals[] {
  const open = positions.filter((p) => !p.isClosed);
  const value = sumBalances(open.map((p) => ({ [p.openingValue.currency]: positionValue(p) })));
  const uninvested = sumBalances([
    account.balance,
    ...open.map((p) => ({ [p.openingValue.currency]: -p.openingValue.amount })),
  ]);
  const currencies = sortCurrencies([
    ...Object.keys(value),
    ...rois.map((r) => r.currency),
    ...(account.isInvestmentAccount ? balanceLines(account.balance).map((l) => l.currency) : []),
  ]);
  return currencies.map((currency) => ({
    currency,
    value: value[currency] ?? null,
    gain: gainPercent(open.filter((p) => p.openingValue.currency === currency)),
    roi: rois.find((r) => r.currency === currency)?.percent ?? null,
    waiting: account.isInvestmentAccount ? (uninvested[currency] ?? 0) : null,
  }));
}

/** The positions under their funds, in the order of the funds, the closed ones last. */
export function fundPositions(funds: readonly FundDTO[], positions: readonly PositionDTO[]): FundPositions[] {
  return funds
    .map((fund) => ({
      fund,
      positions: positions.filter((p) => p.fundId === fund.id).sort((a, b) => +a.isClosed - +b.isClosed),
    }))
    .filter((group) => group.positions.length > 0);
}
