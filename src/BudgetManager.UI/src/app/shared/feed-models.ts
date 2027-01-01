import { AllocationDTO } from './allocation-models';
import { Money } from './models';

/** `FeedItemDTO.type` as the API serializes it (no `JsonStringEnumConverter`, so a number). */
export const FeedItemType = {
  Income: 0,
  Expense: 1,
  Transfer: 2,
  Exchange: 3,
  Allocation: 4,
} as const;

export type FeedItemTypeName = keyof typeof FeedItemType;
export type FeedItemTypeCode = (typeof FeedItemType)[FeedItemTypeName];

export interface FeedFundTransactionDTO {
  id: string;
  fundId: string;
  fundName: string;
  value: Money;
}

export interface FeedItemDTO {
  id: string;
  type: FeedItemTypeCode;
  date: string;
  title?: string | null;
  accountId?: string | null;
  accountName?: string | null;
  targetAccountId?: string | null;
  targetAccountName?: string | null;
  fundId?: string | null;
  fundName?: string | null;
  value: Money;
  received?: Money | null;
  /** True for any opening row (initial balance or initial allocation). */
  isInitial: boolean;
  /** Set when the item is the closing result of an investment, which is changed only through the investment. */
  positionId?: string | null;
  allocated: number;
  fundTransactions: FeedFundTransactionDTO[];
}

export interface BudgetFeedPageDTO {
  items: FeedItemDTO[];
  total: number;
  offset: number;
  limit: number;
}

export interface FeedFilters {
  from?: string;
  to?: string;
  types?: FeedItemTypeName[];
  search?: string;
  accountId?: string;
  fundId?: string;
}

export interface TransactionCopy {
  id: string;
  accountId: string;
  value: Money;
  title?: string | null;
  allocated: boolean;
  fundId?: string | null;
}

export type AllocationEdit = Omit<AllocationDTO, 'steps'>;

export type AllocationCopy = Omit<AllocationEdit, 'date' | 'isInitial'>;

export interface TransferRef {
  id: string;
  accountId: string;
}

export interface FundTransferCopy {
  fromFundId: string;
  toFundId: string;
  value: Money;
  title: string | null;
}

export interface FundTransferEdit extends FundTransferCopy {
  id: string;
  date: string;
}

export interface TransferCopy {
  accountId: string;
  targetAccountId?: string | null;
  value: Money;
  received?: Money | null;
  title?: string | null;
}
