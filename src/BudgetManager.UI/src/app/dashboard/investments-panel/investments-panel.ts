import { CdkDragHandle } from '@angular/cdk/drag-drop';
import { CdkScrollable } from '@angular/cdk/scrolling';
import { Component, computed, inject, input } from '@angular/core';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetStore } from '../../shared/budget-store';
import { formatDate } from '../../shared/date';
import { InvestmentIcon } from '../../shared/investment-icon';
import { AccountDTO } from '../../shared/models';
import { formatAmount, signedPercent } from '../../shared/money';
import { UiState } from '../../shared/ui-state';
import { fundPositions, gainPercent, investmentTotals, positionValue } from './investments';

@Component({
  selector: 'app-investments-panel',
  imports: [CdkDragHandle, CdkScrollable, InvestmentIcon, TranslatePipe],
  templateUrl: './investments-panel.html',
  styleUrl: './investments-panel.scss',
})
export class InvestmentsPanel {
  private readonly store = inject(BudgetStore);

  readonly account = input.required<AccountDTO>();

  protected readonly formatAmount = formatAmount;
  protected readonly formatDate = formatDate;
  protected readonly signedPercent = signedPercent;
  protected readonly gainPercent = gainPercent;
  protected readonly positionValue = positionValue;
  protected readonly showClosed = inject(UiState).persisted('investments.showClosed', false);

  protected readonly positions = computed(() =>
    this.store.budget()!.positions.filter((p) => p.accountId === this.account().id),
  );
  protected readonly totals = computed(() =>
    investmentTotals(
      this.account(),
      this.positions(),
      this.store.budget()!.annualNetRois.filter((r) => r.accountId === this.account().id),
    ),
  );
  protected readonly closedCount = computed(() => this.positions().filter((p) => p.isClosed).length);
  protected readonly groups = computed(() =>
    fundPositions(
      this.store.funds(),
      this.positions().filter((p) => this.showClosed() || !p.isClosed),
    ),
  );
}
