import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetService } from '../../shared/budget';
import { httpErrorMessage } from '../../shared/http-error';
import { Modal } from '../../shared/modal';
import { BudgetDTO } from '../../shared/models';

@Component({
  selector: 'app-confirm-delete-budget',
  imports: [Modal, TranslatePipe],
  templateUrl: './confirm-delete-budget.html',
})
export class ConfirmDeleteBudget {
  private readonly budgets = inject(BudgetService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly budget = input<BudgetDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');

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
        next: () => this.leave(budget.id),
        error: (response: HttpErrorResponse) => {
          if (response.status === 403 || response.status === 404) {
            this.leave(budget.id);
            return;
          }
          this.submitting.set(false);
          this.error.set(
            httpErrorMessage(response, {
              invalid: translate('budgetDelete.fallback'),
              fallback: translate('budgetDelete.fallback'),
            }),
          );
        },
      });
  }

  private leave(deletedId: string): void {
    this.saved.emit();
    const remaining = this.budgets.budgetList()?.filter((budget) => budget.id !== deletedId) ?? [];
    const next = remaining.find((budget) => budget.successorId === deletedId) ?? remaining[0];
    if (next) {
      this.budgets.setCurrentBudgetId(next.id);
      this.budgets.requestReload();
      this.router.navigateByUrl('/dashboard');
    } else {
      this.budgets.clearCurrentBudget();
      this.router.navigateByUrl('/new-budget');
    }
  }
}
