import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Subscription, finalize } from 'rxjs';
import { CurrencyTotal, currencyTotals } from '../dashboard/dashboard-data';
import { BudgetService } from './budget';
import { AccountDTO, FundDTO, BudgetDTO, archivedIdsOf } from './models';
import { PageState } from './page-status';
import { UiState } from './ui-state';

@Injectable({ providedIn: 'root' })
export class BudgetStore {
  private readonly budgets = inject(BudgetService);

  private readonly _budget = signal<BudgetDTO | null>(null);
  private readonly _status = signal<PageState>('loading');
  private readonly _loading = signal(false);
  private request?: Subscription;

  readonly budget = this._budget.asReadonly();
  readonly status = this._status.asReadonly();
  /** Also true while a budget that stays on screen is read again. */
  readonly loading = this._loading.asReadonly();
  readonly accounts = computed<AccountDTO[]>(() => this._budget()?.accounts ?? []);
  readonly funds = computed<FundDTO[]>(() => this._budget()?.funds ?? []);
  readonly archivedIds = computed(() => archivedIdsOf([...this.accounts(), ...this.funds()]));
  readonly showArchived = inject(UiState).persisted('dashboard.showArchived', false);
  readonly closed = computed(() => !!this._budget()?.successorId);
  readonly totals = computed<CurrencyTotal[]>(() => {
    const budget = this._budget();
    return budget ? currencyTotals(budget) : [];
  });

  constructor() {
    effect(() => {
      const id = this.budgets.currentBudgetId();
      this.budgets.reloadTick();
      untracked(() => this.load(id, true));
    });
  }

  retry(): void {
    this.load(this.budgets.currentBudgetId(), false);
  }

  private load(id: string | null, keepOnScreen: boolean): void {
    this.request?.unsubscribe();
    if (!id) {
      this._budget.set(null);
      this._status.set('no-budget');
      return;
    }
    const quiet = keepOnScreen && this._status() === 'ready' && this._budget()?.id === id;
    if (!quiet) {
      if (this._budget()?.id !== id) this._budget.set(null);
      this._status.set('loading');
    }
    this._loading.set(true);
    this.request = this.budgets
      .getBudget(id)
      .pipe(finalize(() => this._loading.set(false)))
      .subscribe({
        next: (budget) => {
          this.budgets.currentBudgetName.set(budget.name);
          this._budget.set(budget);
          this._status.set('ready');
        },
        error: (error: HttpErrorResponse) => {
          if (error.status === 404 || error.status === 403) {
            this.budgets.clearCurrentBudget();
            this.budgets.refreshBudgets();
            this._budget.set(null);
            this._status.set('no-budget');
            return;
          }
          if (!quiet) this._status.set('error');
        },
      });
  }
}
