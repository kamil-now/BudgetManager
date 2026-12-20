import { InitialFundAmount } from '../shared/allocation-models';
import { compareCurrencies } from '../shared/money';

export interface PlanFund {
  name: string;
}

export interface PlanBudget {
  name: string;
  funds: readonly PlanFund[];
}

export interface PlanAccount {
  amount: number | null;
  currency: string;
}

export type FundAmounts = Record<string, number | null>;

export interface AllocationPlan {
  currency: string;
  total: number;
  amounts: FundAmounts;
}

export const fundKey = (budget: number, fund: number): string => `${budget}:${fund}`;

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
  budgets: readonly PlanBudget[],
  accounts: readonly PlanAccount[],
  previous: readonly AllocationPlan[],
): AllocationPlan[] {
  return accountTotals(accounts).map(({ currency, total }) => {
    const before = previous.find((p) => p.currency === currency);
    return { currency, total, amounts: before ? keepExisting(before.amounts, budgets) : {} };
  });
}

export function toInitialFundAmounts(
  budgets: readonly PlanBudget[],
  plans: readonly AllocationPlan[],
): InitialFundAmount[] {
  const result: InitialFundAmount[] = [];
  for (const plan of plans) {
    if (plan.total <= 0) continue;
    budgets.forEach((budget, b) =>
      budget.funds.forEach((fund, f) => {
        const amount = plan.amounts[fundKey(b, f)] ?? 0;
        if (cents(amount) <= 0) return;
        result.push({
          budgetName: budget.name.trim(),
          fundName: fund.name.trim(),
          value: { amount: cents(amount) / 100, currency: plan.currency },
        });
      }),
    );
  }
  return result;
}

function keepExisting(amounts: FundAmounts, budgets: readonly PlanBudget[]): FundAmounts {
  const kept: FundAmounts = {};
  budgets.forEach((budget, b) =>
    budget.funds.forEach((_, f) => {
      const key = fundKey(b, f);
      if (key in amounts) kept[key] = amounts[key];
    }),
  );
  return kept;
}
