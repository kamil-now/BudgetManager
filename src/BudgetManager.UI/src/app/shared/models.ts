import { AllocationStepDTO, InitialFundAmount } from './allocation-models';

export interface Money {
  amount: number;
  currency: string;
}

export type Balance = Record<string, number>;

export interface FundDTO {
  id: string;
  balance: Balance;
  name: string;
  isArchived: boolean;
  isUsed: boolean;
}

export interface BudgetDTO {
  id: string;
  balance: Balance;
  name: string;
  funds: FundDTO[];
}

export interface AccountDTO {
  id: string;
  balance: Balance;
  name: string;
  isArchived: boolean;
}

export function pickable<T extends { id: string; isArchived: boolean }>(
  items: readonly T[],
  picked: readonly (string | null | undefined)[] = [],
): T[] {
  return items.filter((x) => !x.isArchived || picked.includes(x.id));
}

export function archivedIdsOf(items: readonly { id: string; isArchived: boolean }[]): ReadonlySet<string> {
  return new Set(items.filter((x) => x.isArchived).map((x) => x.id));
}

export interface LedgerDTO {
  id: string;
  balance: Balance;
  name: string;
  budgets: BudgetDTO[];
  accounts: AccountDTO[];
}

export interface LedgerListItem {
  id: string;
  name: string;
  balance?: Balance | null;
}

export interface AccountTransactionDTO {
  id: string;
  accountId: string;
  value: Money;
  received?: Money | null;
  date: string;
  targetAccountId?: string | null;
  title?: string | null;
  steps?: AllocationStepDTO[] | null;
  fundId?: string | null;
}

export interface StatisticsFilters {
  includeInitialBalance?: boolean;
  from?: string;
  to?: string;
}

export interface Summary {
  total: number;
  average: number;
  min: number;
  max: number;
}

export type SummaryByCurrency = Record<string, Summary>;

export interface NamedStatisticsDTO {
  name: string;
  income: SummaryByCurrency;
  expense: SummaryByCurrency;
}

export interface FundFlowDTO {
  allocated: number;
  spent: number;
  netChange: number;
  ending: number;
}

export type FundFlowByCurrency = Record<string, FundFlowDTO>;

export interface FundStatisticsDTO {
  id: string;
  name: string;
  flows: FundFlowByCurrency;
}

export interface BudgetStatisticsDTO {
  id: string;
  name: string;
  totals: FundFlowByCurrency;
  funds: FundStatisticsDTO[];
}

export interface LedgerStatisticsDTO {
  totalIncome: SummaryByCurrency;
  totalExpense: SummaryByCurrency;
  accounts: NamedStatisticsDTO[];
  fundTotals: FundFlowByCurrency;
  budgets: BudgetStatisticsDTO[];
}

export interface AllocationTemplateDTO {
  id: string;
  name: string;
  minimumAmount: number;
  steps: AllocationTemplateStepDTO[];
}

export interface AllocationTemplateStepDTO {
  fundId: string;
  fundName: string;
  sequence: number;
  type: number;
  value: number | null;
}

export interface CreateAllocationTemplateBody {
  name: string;
  steps: AllocationStepDTO[];
}

export interface UpdateAllocationTemplateBody {
  name: string;
  steps: AllocationStepDTO[];
}

export interface CreateFundInput {
  name: string;
}

export interface CreateBudgetInput {
  name: string;
  funds: CreateFundInput[];
}

export interface LedgerDefaults {
  name: string;
  budgets: { name: string; funds: string[] }[];
  accounts: string[];
}

export interface CreateLedgerCommand {
  name: string;
  budgets: CreateBudgetInput[];
  accounts: { initialBalance: Money; name: string }[];
  initialFundAmounts?: InitialFundAmount[];
}
