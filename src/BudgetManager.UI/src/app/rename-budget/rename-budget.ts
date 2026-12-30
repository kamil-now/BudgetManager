import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { BudgetService } from '../shared/budget';
import { httpErrorMessage } from '../shared/http-error';
import { Modal } from '../shared/modal';
import { BudgetDTO } from '../shared/models';

@Component({
  selector: 'app-rename-budget',
  imports: [FormsModule, Modal, TranslatePipe],
  templateUrl: './rename-budget.html',
})
export class RenameBudget {
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);

  readonly budget = input<BudgetDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected name = '';

  constructor() {
    effect(() => {
      this.name = this.budget()?.name ?? '';
      this.submitting.set(false);
      this.error.set('');
    });
  }

  protected submit(): void {
    const budget = this.budget();
    if (!budget || this.submitting()) return;
    const name = this.name.trim();
    if (!name) return this.error.set(translate('wizard.err.budgetName'));

    this.error.set('');
    this.submitting.set(true);
    this.budgets
      .updateBudget(budget.id, name)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.budgets.requestReload();
          this.saved.emit();
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(
            httpErrorMessage(response, {
              invalid: translate('error.invalidDetails'),
              gone: translate('error.budgetGone'),
              fallback: translate('budgetRename.fallback'),
            }),
          );
        },
      });
  }
}
