import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { positionValue } from '../dashboard/investments-panel/investments';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { toIso, today } from '../shared/date';
import { httpErrorMessage } from '../shared/http-error';
import { Modal } from '../shared/modal';
import { PositionDTO } from '../shared/models';
import { formatMoney, hasAtMostTwoDecimals } from '../shared/money';
import { PositionService } from '../shared/position';

@Component({
  selector: 'app-close-position',
  imports: [FormsModule, Modal, TranslatePipe],
  templateUrl: './close-position.html',
})
export class ClosePosition {
  private readonly positions = inject(PositionService);
  private readonly budgets = inject(BudgetService);
  private readonly store = inject(BudgetStore);
  private readonly destroyRef = inject(DestroyRef);

  readonly position = input<PositionDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly value = signal<number | null>(null);
  protected date = today();

  /** What closing at the entered value books on the account and the fund. */
  protected readonly booking = computed(() => {
    const position = this.position();
    const value = this.value();
    if (!position || value === null) return '';
    const gain = Math.round((value - position.openingValue.amount) * 100) / 100;
    if (gain === 0) return translate('position.booksNothing');
    return translate(gain > 0 ? 'position.booksIncome' : 'position.booksExpense', {
      amount: formatMoney(Math.abs(gain), position.openingValue.currency),
      account: this.store.accounts().find((a) => a.id === position.accountId)!.name,
      fund: this.store.funds().find((f) => f.id === position.fundId)!.name,
    });
  });

  constructor() {
    effect(() => {
      const position = this.position();
      untracked(() => {
        this.error.set('');
        this.submitting.set(false);
        this.date = today();
        this.value.set(position ? positionValue(position) : null);
      });
    });
  }

  protected submit(): void {
    const value = this.value();
    if (this.submitting()) return;
    if (!this.date) return this.error.set(translate('error.chooseDate'));
    if (value === null || value < 0) return this.error.set(translate('error.amountNotNegative'));
    if (!hasAtMostTwoDecimals(value)) return this.error.set(translate('error.twoDecimals'));

    this.error.set('');
    this.submitting.set(true);
    this.positions
      .closePosition(this.position()!.id, toIso(this.date), value)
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
              gone: translate('position.gone'),
              fallback: translate('position.fallback'),
            }),
          );
        },
      });
  }
}
