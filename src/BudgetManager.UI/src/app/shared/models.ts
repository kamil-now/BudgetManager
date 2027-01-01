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

export interface AccountDTO {
  id: string;
  balance: Balance;
  name: string;
  isArchived: boolean;
  isInvestmentAccount: boolean;
}

export interface PayoutDTO {
  date: string;
  amount: number;
}

/** A payout whose money came to an account as an income of this budget. */
export interface LinkedPayoutDTO extends PayoutDTO {
  id: string;
  accountId: string;
}

export interface PositionDTO {
  id: string;
  accountId: string;
  fundId: string;
  name: string;
  openedOn: string;
  openingValue: Money;
  /** The current value of an open position or the closing value of a closed one; null until it is updated. */
  lastValue: number | null;
  lastValueDate: string | null;
  isClosed: boolean;
  taxPercent: number | null;
  annualNetRoi: number | null;
  payouts: LinkedPayoutDTO[];
  earlierPayouts: PayoutDTO[];
}

export interface AnnualNetRoiDTO {
  accountId: string;
  currency: string;
  percent: number;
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

export interface BudgetDTO {
  id: string;
  balance: Balance;
  name: string;
  successorId: string | null;
  funds: FundDTO[];
  accounts: AccountDTO[];
  positions: PositionDTO[];
  annualNetRois: AnnualNetRoiDTO[];
}

export interface BudgetListItem {
  id: string;
  name: string;
  successorId: string | null;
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
  /** The investment that paid an income. */
  positionId?: string | null;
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
  totalIncome: SummaryByCurrency;
  totalExpense: SummaryByCurrency;
  accounts: NamedStatisticsDTO[];
  fundTotals: FundFlowByCurrency;
  funds: FundStatisticsDTO[];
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

export interface BudgetDefaults {
  name: string;
  funds: string[];
  accounts: string[];
}

export interface CloseBudgetCommand {
  successorName: string;
  funds: (CreateFundInput & { continuedFundId: string | null })[];
  initialFundAmounts: InitialFundAmount[];
  excludedAccountIds: string[];
}

export interface CreateBudgetCommand {
  name: string;
  funds: CreateFundInput[];
  accounts: { initialBalance: Money; name: string }[];
  initialFundAmounts?: InitialFundAmount[];
}
