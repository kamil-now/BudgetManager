import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetService } from '../../shared/budget';
import { httpErrorMessage } from '../../shared/http-error';
import { Modal } from '../../shared/modal';
import { PositionDTO } from '../../shared/models';
import { PositionService } from '../../shared/position';

@Component({
  selector: 'app-confirm-delete-position',
  imports: [Modal, TranslatePipe],
  templateUrl: './confirm-delete-position.html',
})
export class ConfirmDeletePosition {
  private readonly positions = inject(PositionService);
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);

  readonly position = input<PositionDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  constructor() {
    effect(() => {
      this.position();
      this.submitting.set(false);
      this.error.set('');
    });
  }

  protected confirm(): void {
    const position = this.position();
    if (!position || this.submitting()) return;
    this.error.set('');
    this.submitting.set(true);
    this.positions
      .deletePosition(position.id)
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
              invalid: translate('position.deleteFallback'),
              gone: translate('position.gone'),
              fallback: translate('position.deleteFallback'),
            }),
          );
        },
      });
  }
}
