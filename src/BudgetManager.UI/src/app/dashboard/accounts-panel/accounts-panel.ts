import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { CdkScrollable } from '@angular/cdk/scrolling';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { AccountService } from '../../shared/account';
import { httpErrorMessage } from '../../shared/http-error';
import { BudgetService } from '../../shared/budget';
import { BudgetStore } from '../../shared/budget-store';
import { InvestmentIcon } from '../../shared/investment-icon';
import { AccountDTO } from '../../shared/models';
import { balanceLines } from '../../shared/money';
import { UiActions } from '../../shared/ui-actions';
import { Scope, isScope } from '../dashboard-data';

@Component({
  selector: 'app-accounts-panel',
  imports: [CdkDrag, CdkDragHandle, CdkDropList, CdkScrollable, InvestmentIcon, TranslatePipe],
  templateUrl: './accounts-panel.html',
  styleUrl: './accounts-panel.scss',
})
export class AccountsPanel {
  private readonly ui = inject(UiActions);
  private readonly accountService = inject(AccountService);
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);

  readonly accounts = input.required<AccountDTO[]>();
  readonly scope = input<Scope | null>(null);
  readonly scopeChange = output<Scope | null>();

  protected readonly balanceLines = balanceLines;
  protected readonly error = signal('');
  private readonly store = inject(BudgetStore);
  protected readonly closed = this.store.closed;
  protected readonly showArchived = this.store.showArchived;

  protected readonly items = linkedSignal(() => this.accounts());
  protected readonly archivedCount = computed(() => this.items().filter((a) => a.isArchived).length);
  protected readonly shown = computed(() =>
    this.showArchived() ? this.items() : this.items().filter((a) => !a.isArchived),
  );

  /* Archived accounts stay last. */
  protected readonly accountSlot = (index: number): boolean => index < this.items().length - this.archivedCount();

  protected isScoped(account: AccountDTO): boolean {
    return isScope(this.scope(), 'account', account.id);
  }

  protected toggle(account: AccountDTO): void {
    this.scopeChange.emit(this.isScoped(account) ? null : { kind: 'account', id: account.id });
  }

  protected addAccount(): void {
    this.ui.open({ kind: 'account' });
  }

  protected edit(account: AccountDTO): void {
    this.ui.open({ kind: 'account', account });
  }

  protected dropAccount(event: CdkDragDrop<AccountDTO[], AccountDTO[], AccountDTO>): void {
    if (event.previousIndex === event.currentIndex) return;
    const accounts = [...this.items()];
    moveItemInArray(accounts, event.previousIndex, event.currentIndex);
    this.items.set(accounts);
    this.error.set('');
    this.accountService
      .moveAccount(event.item.data.id, event.currentIndex)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.budgets.requestReload(),
        error: (response: HttpErrorResponse) => {
          this.items.set(this.accounts());
          this.error.set(
            httpErrorMessage(response, {
              invalid: translate('account.moveFallback'),
              gone: translate('account.gone'),
              fallback: translate('account.moveFallback'),
            }),
          );
          this.budgets.requestReload();
        },
      });
  }
}
