import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetService } from '../../shared/budget';
import { httpErrorMessage } from '../../shared/http-error';
import { LedgerService } from '../../shared/ledger';
import { Modal } from '../../shared/modal';
import { BudgetDTO } from '../../shared/models';
import { balanceLines } from '../../shared/money';

@Component({
  selector: 'app-confirm-delete-budget',
  imports: [Modal, TranslatePipe],
  templateUrl: './confirm-delete-budget.html',
})
export class ConfirmDeleteBudget {
  private readonly budgets = inject(BudgetService);
  private readonly ledgers = inject(LedgerService);
  private readonly destroyRef = inject(DestroyRef);

  readonly budget = input<BudgetDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly balance = computed(() => balanceLines(this.budget()?.balance));

  constructor() {
    effect(() => {
      this.budget();
      this.submitting.set(false);
      this.error.set('');
    });
  }

  protected confirm(): void {
    const budget = this.budget();
    if (!budget || this.submitting()) return;
    this.error.set('');
    this.submitting.set(true);
    this.budgets
      .deleteBudget(budget.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.ledgers.requestReload();
          this.saved.emit();
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(
            httpErrorMessage(response, {
              invalid: translate('budgetDelete.usedByTemplate'),
              gone: translate('budget.gone'),
              fallback: translate('budgetDelete.fallback'),
            }),
          );
        },
      });
  }
}
