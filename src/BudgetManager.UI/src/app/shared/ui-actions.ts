import { Injectable, signal } from '@angular/core';
import {
  AllocationCopy,
  AllocationEdit,
  FeedItemDTO,
  FundTransferCopy,
  FundTransferEdit,
  TransactionCopy,
  TransferCopy,
  TransferRef,
} from './feed-models';
import { AccountDTO, AccountTransactionDTO, BudgetDTO, FundDTO, PositionDTO } from './models';

export type TransactionKind = 'income' | 'expense';

export type ActiveDialog =
  | {
    kind: 'transaction';
    initialKind: TransactionKind;
    transaction?: AccountTransactionDTO;
    copy?: TransactionCopy;
    startAllocating?: boolean;
    payoutOf?: PositionDTO;
  }
  | { kind: 'transfer'; transfer?: TransferRef; copy?: TransferCopy }
  | { kind: 'exchange'; transfer?: TransferRef; copy?: TransferCopy }
  | { kind: 'fundTransfer'; transfer?: FundTransferEdit; copy?: FundTransferCopy }
  | { kind: 'confirmDelete'; item: FeedItemDTO }
  | { kind: 'account'; account?: AccountDTO }
  | { kind: 'position'; id: string }
  | { kind: 'positionForm'; position?: PositionDTO; accountId?: string }
  | { kind: 'closePosition'; position: PositionDTO }
  | { kind: 'deletePosition'; position: PositionDTO }
  | { kind: 'fund'; fund?: FundDTO }
  | { kind: 'templates'; funds: readonly FundDTO[] }
  | { kind: 'deleteFund'; fund: FundDTO }
  | { kind: 'renameBudget'; budget: BudgetDTO }
  | { kind: 'deleteBudget'; budget: BudgetDTO }
  | {
    kind: 'allocate';
    currency?: string;
    income?: AccountTransactionDTO;
    allocation?: AllocationEdit;
    copy?: AllocationCopy;
  };

export type DialogKind = ActiveDialog['kind'];
export type DialogOf<K extends DialogKind> = Extract<ActiveDialog, { kind: K }>;

@Injectable({ providedIn: 'root' })
export class UiActions {
  private readonly _active = signal<ActiveDialog | null>(null);
  readonly active = this._active.asReadonly();

  open(dialog: ActiveDialog): void {
    this._active.set(dialog);
  }

  close(): void {
    this._active.set(null);
  }

  of<K extends DialogKind>(kind: K): DialogOf<K> | null {
    const active = this._active();
    return active?.kind === kind ? (active as DialogOf<K>) : null;
  }
}
