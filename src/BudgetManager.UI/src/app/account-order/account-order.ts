import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { httpErrorMessage } from '../shared/http-error';
import { LedgerService } from '../shared/ledger';
import { Modal } from '../shared/modal';
import { AccountDTO } from '../shared/models';

@Component({
  selector: 'app-account-order',
  imports: [CdkDrag, CdkDragHandle, CdkDropList, Modal, TranslatePipe],
  templateUrl: './account-order.html',
  styleUrl: './account-order.scss',
})
export class AccountOrder {
  private readonly ledgers = inject(LedgerService);
  private readonly destroyRef = inject(DestroyRef);

  readonly open = input(false);
  readonly accounts = input<AccountDTO[]>([]);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly active = signal<AccountDTO[]>([]);
  protected readonly archived = computed(() => this.accounts().filter((a) => a.isArchived));

  constructor() {
    effect(() => {
      if (this.open()) untracked(() => this.reset());
    });
  }

  protected drop(event: CdkDragDrop<unknown>): void {
    if (event.previousIndex === event.currentIndex) return;
    const list = [...this.active()];
    moveItemInArray(list, event.previousIndex, event.currentIndex);
    this.active.set(list);
  }

  protected submit(): void {
    if (this.submitting()) return;
    const ledgerId = this.ledgers.currentLedgerId();
    if (!ledgerId) return this.error.set(translate('error.noLedger'));

    this.error.set('');
    this.submitting.set(true);
    this.ledgers
      .updateAccountOrder(ledgerId, this.active().map((a) => a.id))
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
              invalid: translate('error.invalidDetails'),
              gone: translate('error.ledgerGone'),
              fallback: translate('accounts.orderFallback'),
            }),
          );
        },
      });
  }

  private reset(): void {
    this.error.set('');
    this.submitting.set(false);
    this.active.set(this.accounts().filter((a) => !a.isArchived));
  }
}
