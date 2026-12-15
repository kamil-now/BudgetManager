import { CdkDrag } from '@angular/cdk/drag-drop';
import { Component, ElementRef, computed, inject, input, output, signal } from '@angular/core';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { MenuButton, MenuEntry } from '../../shared/menu-button';
import { BudgetDTO, FundDTO } from '../../shared/models';
import { balanceLines } from '../../shared/money';
import { UiActions } from '../../shared/ui-actions';
import { UiState } from '../../shared/ui-state';
import { Scope, isScope } from '../dashboard-data';

@Component({
  selector: 'app-budget-card',
  imports: [CdkDrag, MenuButton, TranslatePipe],
  templateUrl: './budget-card.html',
  styleUrl: './budget-card.scss',
  host: { 'class': 'budget', '[style.min-height.px]': 'lockedHeight()' },
})
export class BudgetCard {
  private readonly ui = inject(UiActions);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /* While a tile is dragged out, the card keeps its height so the cards below do not jump. */
  protected readonly lockedHeight = signal<number | null>(null);

  readonly budget = input.required<BudgetDTO>();
  readonly scope = input<Scope | null>(null);
  readonly showArchived = input(false);
  readonly scopeChange = output<Scope | null>();

  protected readonly balanceLines = balanceLines;

  protected readonly funds = computed(() =>
    this.showArchived() ? this.budget().funds : this.budget().funds.filter((f) => !f.isArchived),
  );

  private readonly uiState = inject(UiState);
  private readonly collapsed = this.uiState.persistedSet('budgets.collapsed');

  protected readonly expanded = computed(() => !this.collapsed().has(this.budget().id));

  protected toggleExpanded(): void {
    this.uiState.toggle(this.collapsed, this.budget().id);
  }

  protected lockHeight(): void {
    this.lockedHeight.set(this.host.nativeElement.offsetHeight);
  }

  protected unlockHeight(): void {
    this.lockedHeight.set(null);
  }

  protected isBudgetScoped(budget: BudgetDTO): boolean {
    return isScope(this.scope(), 'budget', budget.id);
  }

  protected isFundScoped(fund: FundDTO): boolean {
    return isScope(this.scope(), 'fund', fund.id);
  }

  protected toggleBudget(budget: BudgetDTO): void {
    this.scopeChange.emit(
      this.isBudgetScoped(budget) ? null : { kind: 'budget', id: budget.id, name: budget.name },
    );
  }

  protected toggleFund(budget: BudgetDTO, fund: FundDTO): void {
    this.scopeChange.emit(
      this.isFundScoped(fund)
        ? null
        : { kind: 'fund', id: fund.id, name: fund.name, budgetName: budget.name },
    );
  }

  protected readonly menu = computed((): MenuEntry[] => [
    { type: 'item', id: 'edit', label: translate('budget.edit') },
    { type: 'separator' },
    { type: 'item', id: 'delete', label: translate('budgetDelete.action') },
  ]);

  protected onAction(action: string): void {
    const budget = this.budget();
    if (action === 'edit') this.ui.open({ kind: 'budget', budget });
    if (action === 'delete') this.ui.open({ kind: 'deleteBudget', budget });
  }
}
