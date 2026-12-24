import { Money } from './models';

export interface AllocationStepDTO {
  fundId: string;
  sequence: number;
  type: number;
  value: number | null;
}

export interface AllocationDTO {
  id: string;
  currency: string;
  amount: number;
  date: string;
  title: string | null;
  isInitial: boolean;
  steps: AllocationStepDTO[];
}

export interface CreateAllocationBody {
  currency: string;
  steps: AllocationStepDTO[];
  amount?: number | null;
  date?: string | null;
  title?: string | null;
}

export interface UpdateAllocationBody {
  currency: string;
  amount: number;
  steps: AllocationStepDTO[];
  date: string;
  title?: string | null;
}

export interface InitialFundAmount {
  budgetName: string;
  fundName: string;
  value: Money;
}
