import { Money } from './models';

export interface FundAmount {
  fundId: string;
  amount: number;
}

export interface AllocationStepDTO {
  fundId: string;
  sequence: number;
  type: number;
  value: number | null;
}

export interface AllocationDTO {
  templateId?: string | null;
  lines?: AllocationStepDTO[] | null;
}

export interface CreateAllocationBody {
  currency: string;
  allocation: AllocationDTO;
  amount?: number | null;
  date?: string | null;
  title?: string | null;
}

export interface UpdateAllocationBody {
  currency: string;
  amount: number;
  allocation: AllocationDTO;
  date: string;
  title?: string | null;
}

export interface InitialAllocation {
  budget: string;
  fund: string;
  value: Money;
}
