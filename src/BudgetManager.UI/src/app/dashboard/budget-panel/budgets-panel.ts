import { CdkScrollable } from '@angular/cdk/scrolling';
import { Component, computed, inject, input, output } from '@angular/core';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetDTO } from '../../shared/models';
import { UiActions } from '../../shared/ui-actions';
import { UiState } from '../../shared/ui-state';
import { Scope } from '../dashboard-data';
import { BudgetCard } from '../budget-card/budget-card';

@Component({
  selector: 'app-budgets-panel',
  imports: [BudgetCard, CdkScrollable, TranslatePipe],
  templateUrl: './budgets-panel.html',
  styleUrl: './budgets-panel.scss',
})
export class BudgetsPanel {
  private readonly ui = inject(UiActions);

  readonly budgets = input.required<BudgetDTO[]>();
  readonly scope = input<Scope | null>(null);
  readonly scopeChange = output<Scope | null>();

  protected readonly showArchived = inject(UiState).persisted('budgets.showArchived', false);
  protected readonly archivedCount = computed(
    () => this.budgets()
      .flatMap((b) => b.funds)
      .filter((f) => f.isArchived).length,
  );

  protected newBudget(): void {
    this.ui.open({ kind: 'budget' });
  }

  protected openTemplates(): void {
    this.ui.open({ kind: 'templates', budgets: this.budgets() });
  }
}
