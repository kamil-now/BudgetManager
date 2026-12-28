import { InitialFundAmount } from '../shared/allocation-models';
import { compareCurrencies } from '../shared/money';

export interface PlanFund {
  name: string;
}

export interface PlanAccount {
  amount: number | null;
  currency: string;
}

export type FundAmounts = Record<number, number | null>;

export interface AllocationPlan {
  currency: string;
  total: number;
  amounts: FundAmounts;
}

const cents = (amount: number | null | undefined): number => Math.round((amount ?? 0) * 100);

export function accountTotals(accounts: readonly PlanAccount[]): { currency: string; total: number }[] {
  const totals = new Map<string, number>();
  for (const a of accounts) totals.set(a.currency, (totals.get(a.currency) ?? 0) + cents(a.amount));
  return [...totals]
    .sort(([a], [b]) => compareCurrencies(a, b))
    .map(([currency, total]) => ({ currency, total: total / 100 }));
}

export function leftover(total: number, amounts: FundAmounts): number {
  const allocated = Object.values(amounts).reduce((sum: number, a) => sum + cents(a), 0);
  return (cents(total) - allocated) / 100;
}

export function planAllocations(
  funds: readonly PlanFund[],
  accounts: readonly PlanAccount[],
  previous: readonly AllocationPlan[],
): AllocationPlan[] {
  return accountTotals(accounts).map(({ currency, total }) => {
    const before = previous.find((p) => p.currency === currency);
    return { currency, total, amounts: before ? keepExisting(before.amounts, funds) : {} };
  });
}

export function toInitialFundAmounts(
  funds: readonly PlanFund[],
  plans: readonly AllocationPlan[],
): InitialFundAmount[] {
  const result: InitialFundAmount[] = [];
  for (const plan of plans) {
    if (plan.total <= 0) continue;
    funds.forEach((fund, f) => {
      const amount = plan.amounts[f] ?? 0;
      if (cents(amount) <= 0) return;
      result.push({
        fundName: fund.name.trim(),
        value: { amount: cents(amount) / 100, currency: plan.currency },
      });
    });
  }
  return result;
}

function keepExisting(amounts: FundAmounts, funds: readonly PlanFund[]): FundAmounts {
  const kept: FundAmounts = {};
  funds.forEach((_, f) => {
    if (f in amounts) kept[f] = amounts[f];
  });
  return kept;
}
