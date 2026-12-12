import { Money } from './models';

export interface FundAmount {
  fundId: string;
  amount: number;
}

export interface AllocationLineInput {
  fundId: string;
  sequence: number;
  type: number;
  amount?: number | null;
  percent?: number | null;
}

export interface AllocationInput {
  templateId?: string | null;
  lines?: AllocationLineInput[] | null;
}

export interface AllocateFundsBody {
  currency: string;
  allocation: AllocationInput;
  amount?: number | null;
  date?: string | null;
  title?: string | null;
}

export interface UpdateAllocationBody {
  currency: string;
  amount: number;
  allocation: AllocationInput;
  date: string;
  title?: string | null;
}

export interface InitialAllocation {
  budget: string;
  fund: string;
  value: Money;
}
