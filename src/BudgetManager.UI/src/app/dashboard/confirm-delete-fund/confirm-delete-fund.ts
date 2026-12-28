import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { FundService } from '../../shared/fund';
import { httpErrorMessage } from '../../shared/http-error';
import { BudgetService } from '../../shared/budget';
import { Modal } from '../../shared/modal';
import { FundDTO } from '../../shared/models';

@Component({
  selector: 'app-confirm-delete-fund',
  imports: [Modal, TranslatePipe],
  templateUrl: './confirm-delete-fund.html',
})
export class ConfirmDeleteFund {
  private readonly funds = inject(FundService);
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);

  readonly fund = input<FundDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  constructor() {
    effect(() => {
      this.fund();
      this.submitting.set(false);
      this.error.set('');
    });
  }

  protected confirm(): void {
    const fund = this.fund();
    if (!fund || this.submitting() || fund.isUsed) return;
    this.error.set('');
    this.submitting.set(true);
    this.funds
      .deleteFund(fund.id)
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
              invalid: translate('fundDelete.usedByTemplate'),
              gone: translate('fund.gone'),
              fallback: translate('fundDelete.fallback'),
            }),
          );
        },
      });
  }
}
