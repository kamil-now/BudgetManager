import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { CdkScrollable } from '@angular/cdk/scrolling';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { FundService } from '../../shared/fund';
import { httpErrorMessage } from '../../shared/http-error';
import { BudgetService } from '../../shared/budget';
import { BudgetStore } from '../../shared/budget-store';
import { MenuButton, MenuEntry } from '../../shared/menu-button';
import { FundDTO } from '../../shared/models';
import { balanceLines } from '../../shared/money';
import { UiActions } from '../../shared/ui-actions';
import { UiState } from '../../shared/ui-state';
import { Scope, isScope } from '../dashboard-data';

@Component({
  selector: 'app-funds-panel',
  imports: [CdkDrag, CdkDragHandle, CdkDropList, CdkScrollable, MenuButton, TranslatePipe],
  templateUrl: './funds-panel.html',
  styleUrl: './funds-panel.scss',
})
export class FundsPanel {
  private readonly ui = inject(UiActions);
  private readonly fundService = inject(FundService);
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);

  readonly funds = input.required<FundDTO[]>();
  readonly scope = input<Scope | null>(null);
  readonly scopeChange = output<Scope | null>();

  protected readonly balanceLines = balanceLines;
  protected readonly showArchived = inject(UiState).persisted('funds.showArchived', false);
  protected readonly error = signal('');
  protected readonly closed = inject(BudgetStore).closed;

  protected readonly items = linkedSignal(() => this.funds());
  protected readonly archivedCount = computed(() => this.items().filter((f) => f.isArchived).length);
  protected readonly shown = computed(() =>
    this.showArchived() ? this.items() : this.items().filter((f) => !f.isArchived),
  );

  protected readonly menu: MenuEntry[] = [
    { type: 'item', id: 'edit', label: translate('fund.edit') },
    { type: 'separator' },
    { type: 'item', id: 'delete', label: translate('fundDelete.action') },
  ];

  /* Archived funds stay last. */
  protected readonly fundSlot = (index: number): boolean => index < this.items().length - this.archivedCount();

  protected isScoped(fund: FundDTO): boolean {
    return isScope(this.scope(), 'fund', fund.id);
  }

  protected toggle(fund: FundDTO): void {
    this.scopeChange.emit(this.isScoped(fund) ? null : { kind: 'fund', id: fund.id, name: fund.name });
  }

  protected newFund(): void {
    this.ui.open({ kind: 'fund' });
  }

  protected openTemplates(): void {
    this.ui.open({ kind: 'templates', funds: this.funds() });
  }

  protected onAction(fund: FundDTO, action: string): void {
    if (action === 'edit') this.ui.open({ kind: 'fund', fund });
    if (action === 'delete') this.ui.open({ kind: 'deleteFund', fund });
  }

  protected dropFund(event: CdkDragDrop<FundDTO[], FundDTO[], FundDTO>): void {
    if (event.previousIndex === event.currentIndex) return;
    const funds = [...this.items()];
    moveItemInArray(funds, event.previousIndex, event.currentIndex);
    this.items.set(funds);
    this.error.set('');
    this.fundService
      .moveFund(event.item.data.id, event.currentIndex)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.budgets.requestReload(),
        error: (response: HttpErrorResponse) => {
          this.items.set(this.funds());
          this.error.set(
            httpErrorMessage(response, {
              invalid: translate('fund.moveFallback'),
              gone: translate('fund.gone'),
              fallback: translate('fund.moveFallback'),
            }),
          );
          this.budgets.requestReload();
        },
      });
  }
}
