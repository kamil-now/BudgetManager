import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { CdkScrollable } from '@angular/cdk/scrolling';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { TranslationKey, translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetService } from '../../shared/budget';
import { httpErrorMessage } from '../../shared/http-error';
import { LedgerService } from '../../shared/ledger';
import { BudgetDTO, FundDTO } from '../../shared/models';
import { UiActions } from '../../shared/ui-actions';
import { UiState } from '../../shared/ui-state';
import { Scope } from '../dashboard-data';
import { BudgetCard } from '../budget-card/budget-card';

const fundListId = (budgetId: string): string => `funds-${budgetId}`;

/** The budget without the fund, or with it at sequence; active funds come first, so the sequence counts among them. */
function withFund(budget: BudgetDTO, fund: FundDTO, sequence: number | null): BudgetDTO {
  const funds = budget.funds.filter((f) => f.id !== fund.id);
  if (sequence !== null) funds.splice(sequence, 0, fund);
  else if (funds.length === budget.funds.length) return budget;
  return { ...budget, funds };
}

@Component({
  selector: 'app-budgets-panel',
  imports: [BudgetCard, CdkDrag, CdkDragHandle, CdkDropList, CdkScrollable, TranslatePipe],
  templateUrl: './budgets-panel.html',
  styleUrl: './budgets-panel.scss',
})
export class BudgetsPanel {
  private readonly ui = inject(UiActions);
  private readonly budgetService = inject(BudgetService);
  private readonly ledgers = inject(LedgerService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly error = signal('');

  readonly budgets = input.required<BudgetDTO[]>();
  readonly scope = input<Scope | null>(null);
  readonly scopeChange = output<Scope | null>();

  protected readonly items = linkedSignal(() => this.budgets());
  protected readonly fundListIds = computed(() => this.items().map((b) => fundListId(b.id)));
  protected readonly fundListId = fundListId;

  protected readonly showArchived = inject(UiState).persisted('budgets.showArchived', false);
  protected readonly archivedCount = computed(
    () => this.items()
      .flatMap((b) => b.funds)
      .filter((f) => f.isArchived).length,
  );

  /* Archived funds stay last; a fund from another card adds one slot. */
  protected readonly fundSlot = (index: number, drag: CdkDrag, drop: CdkDropList<BudgetDTO>): boolean =>
    index < drop.data.funds.filter((f) => !f.isArchived).length + (drag.dropContainer === drop ? 0 : 1);

  protected newBudget(): void {
    this.ui.open({ kind: 'budget' });
  }

  protected dropBudget(event: CdkDragDrop<BudgetDTO[], BudgetDTO[], BudgetDTO>): void {
    if (event.previousIndex === event.currentIndex) return;
    const budgets = [...this.items()];
    moveItemInArray(budgets, event.previousIndex, event.currentIndex);
    this.items.set(budgets);
    this.save(this.budgetService.moveBudget(event.item.data.id, event.currentIndex), 'budget.moveFallback', 'budget.gone');
  }

  protected dropFund(event: CdkDragDrop<BudgetDTO, BudgetDTO, FundDTO>): void {
    const fund = event.item.data;
    const target = event.container.data;
    /* A drop below the archived funds (shown or a collapsed card) lands after the active ones. */
    const sequence = Math.min(event.currentIndex, target.funds.filter((f) => !f.isArchived && f.id !== fund.id).length);
    if (event.previousContainer === event.container && sequence === event.previousIndex) return;
    this.items.update((budgets) => budgets.map((b) => withFund(b, fund, b.id === target.id ? sequence : null)));
    this.save(this.budgetService.moveFund(fund.id, target.id, sequence), 'fund.moveFallback', 'fund.gone');
  }

  protected openTemplates(): void {
    this.ui.open({ kind: 'templates', budgets: this.budgets() });
  }

  private save(request: Observable<void>, fallback: TranslationKey, gone: TranslationKey): void {
    this.error.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.ledgers.requestReload(),
      error: (response: HttpErrorResponse) => {
        this.items.set(this.budgets());
        this.error.set(
          httpErrorMessage(response, { invalid: translate(fallback), gone: translate(gone), fallback: translate(fallback) }),
        );
        this.ledgers.requestReload();
      },
    });
  }
}
