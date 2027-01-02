import { CdkDrag, CdkDragDrop, CdkDropList } from '@angular/cdk/drag-drop';
import { Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { TranslationKey, translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import {
  DEFAULT_DASHBOARD,
  DashboardColumn,
  DashboardLayout,
  DashboardPanel,
  MAX_DASHBOARD_COLUMNS,
  PanelList,
  PanelName,
  movePanel,
  panelKey,
  resizeShares,
  withCards,
  withHiddenCards,
} from '../shared/dashboard-layout';
import { BudgetStore } from '../shared/budget-store';
import { BudgetDTO } from '../shared/models';
import { PageStatus } from '../shared/page-status';
import { PreferencesService } from '../shared/preferences';
import { UiState } from '../shared/ui-state';
import { Viewport } from '../shared/viewport';
import { BalanceCard } from '../shell/balance-card/balance-card';
import { AccountsPanel } from './accounts-panel/accounts-panel';
import { Scope } from './dashboard-data';
import { FundsPanel } from './funds-panel/funds-panel';
import { cardAccounts } from './investments-panel/investments';
import { InvestmentsPanel } from './investments-panel/investments-panel';
import { TransactionsPanel } from './transactions-panel/transactions-panel';

const panelLabels: Record<PanelName, TranslationKey> = {
  accounts: 'accounts.title',
  funds: 'funds.title',
  transactions: 'tx.title',
  investments: 'investments.title',
};

const COLUMN_LIST = 'panel-column-';
const NEW_COLUMN_LIST = 'panel-new-column-';
const KEY_STEP = 2;

@Component({
  selector: 'app-dashboard',
  imports: [
    AccountsPanel,
    BalanceCard,
    CdkDrag,
    CdkDropList,
    FundsPanel,
    InvestmentsPanel,
    PageStatus,
    TransactionsPanel,
    TranslatePipe,
  ],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
})
export class Dashboard {
  protected readonly store = inject(BudgetStore);
  protected readonly viewport = inject(Viewport);
  private readonly prefs = inject(PreferencesService);

  protected readonly scope = signal<Scope | null>(null);

  protected readonly panelKey = panelKey;
  private readonly cards = computed(() => {
    const budget = this.store.budget();
    return budget ? cardAccounts(budget.accounts, budget.positions, this.store.showArchived()) : [];
  });
  protected readonly cardsById = computed(() => new Map(this.cards().map((a) => [a.id, a])));
  protected readonly tabs = computed((): PanelName[] => [
    'accounts',
    'funds',
    'transactions',
    ...(this.cards().length > 0 ? (['investments'] as const) : []),
  ]);
  protected readonly tab = linkedSignal<PanelName[], PanelName>({
    source: this.tabs,
    computation: (tabs, previous) => (previous && tabs.includes(previous.value) ? previous.value : tabs[0]),
  });
  protected readonly panelLabels = panelLabels;

  private readonly storedLayout = computed(
    () => this.prefs.dashboards()[this.store.budget()?.id ?? ''] ?? DEFAULT_DASHBOARD,
  );
  /* With a card for every investments account, which is saved with the next move or resize. */
  private readonly savedLayout = computed(
    () => withCards(this.storedLayout(), this.cards().map((a) => a.id)),
    { equal: (a, b) => JSON.stringify(a) === JSON.stringify(b) },
  );
  protected readonly layout = linkedSignal(this.savedLayout);
  protected readonly dragged = signal<string | null>(null);
  protected readonly canAddColumn = computed(
    () => !this.viewport.phone() && this.layout().columns.length < MAX_DASHBOARD_COLUMNS,
  );
  protected readonly columnLists = computed((): PanelList[] =>
    this.layout().columns.map((_, column) => ({ column })),
  );
  /* One new column list before every column and one after the last. */
  protected readonly newColumnLists = computed((): PanelList[] =>
    [...this.layout().columns, null].map((_, newColumn) => ({ newColumn })),
  );
  /* Only the panel lists connect to each other, not the lists inside a panel. */
  protected readonly panelListIds = computed(() => [
    ...this.columnLists().map((_, i) => `${COLUMN_LIST}${i}`),
    ...this.newColumnLists().map((_, i) => `${NEW_COLUMN_LIST}${i}`),
  ]);
  protected readonly columnListId = (index: number): string => `${COLUMN_LIST}${index}`;
  protected readonly newColumnListId = (index: number): string => `${NEW_COLUMN_LIST}${index}`;

  private readonly uiState = inject(UiState);
  private restoredFor: string | null = null;

  constructor() {
    effect(() => {
      const budget = this.store.budget();
      const scope = this.scope();
      if (!budget) return;
      untracked(() => {
        const key = `scope.${budget.id}`;
        if (this.restoredFor !== budget.id) {
          this.restoredFor = budget.id;
          const saved = this.uiState.read<Scope>(key);
          this.scope.set(saved && scopeExists(budget, saved) ? saved : null);
        } else if (!scopeExists(budget, scope)) {
          this.scope.set(null);
        } else {
          this.uiState.write(key, scope);
        }
      });
    });
  }

  protected hasDefaultHeights(column: DashboardColumn): boolean {
    return JSON.stringify(column.panels) === JSON.stringify(DEFAULT_DASHBOARD.columns[0].panels);
  }

  protected panelLabel(panel: DashboardPanel): string {
    return panel.accountId ? this.cardsById().get(panel.accountId)!.name : translate(panelLabels[panel.name]);
  }

  protected dropPanel(event: CdkDragDrop<PanelList, PanelList, string>): void {
    const list = event.container.data;
    this.save(
      movePanel(
        this.layout(),
        event.item.data,
        'newColumn' in list ? list : { column: list.column, index: event.currentIndex },
      ),
    );
  }

  /** Resizes by the pointer; the handle's parent is the row of columns or the column of panels it divides. */
  protected resize(event: PointerEvent, column: number, panel?: number): void {
    const handle = event.target as HTMLElement;
    if (event.buttons !== 1 || !handle.hasPointerCapture(event.pointerId)) return;
    const rect = handle.parentElement!.getBoundingClientRect();
    const percent =
      panel === undefined
        ? ((event.clientX - rect.left) / rect.width) * 100
        : ((event.clientY - rect.top) / rect.height) * 100;
    this.layout.set(this.resized(column, panel, percent));
  }

  protected step(event: KeyboardEvent, column: number, panel?: number): void {
    const delta = { ArrowLeft: -KEY_STEP, ArrowUp: -KEY_STEP, ArrowRight: KEY_STEP, ArrowDown: KEY_STEP }[
      event.key
    ];
    if (!delta) return;
    event.preventDefault();
    const index = panel ?? column;
    const boundary =
      panel !== undefined && this.hasDefaultHeights(this.layout().columns[column])
        ? renderedBoundary(event.target as HTMLElement)
        : this.shares(column, panel)
          .slice(0, index + 1)
          .reduce((sum, s) => sum + s, 0);
    this.save(this.resized(column, panel, boundary + delta));
  }

  protected saveLayout(): void {
    this.save(this.layout());
  }

  protected retry(): void {
    this.store.retry();
  }

  /** The column widths, or the panel heights of a column. */
  private shares(column: number, panel?: number): number[] {
    const columns = this.layout().columns;
    return panel === undefined ? columns.map((c) => c.width) : columns[column].panels.map((p) => p.height);
  }

  /** Moves the boundary after the column, or after the panel within its column, to `percent`. */
  private resized(column: number, panel: number | undefined, percent: number): DashboardLayout {
    const shares = resizeShares(this.shares(column, panel), panel ?? column, percent);
    const columns = this.layout().columns;
    if (panel === undefined) return { columns: columns.map((c, i) => ({ ...c, width: shares[i] })) };
    const panels = columns[column].panels.map((p, j) => ({ ...p, height: shares[j] }));
    return { columns: columns.map((c, i) => (i === column ? { ...c, panels } : c)) };
  }

  private save(layout: DashboardLayout): void {
    this.layout.set(layout);
    if (JSON.stringify(layout) !== JSON.stringify(this.savedLayout())) {
      const budget = this.store.budget()!;
      const hidden = cardAccounts(budget.accounts, budget.positions, true)
        .map((a) => a.id)
        .filter((id) => !this.cardsById().has(id));
      this.prefs.setDashboard(budget.id, withHiddenCards(layout, this.storedLayout(), hidden));
    }
  }
}

/** The percent of the column above the handle, which differs from the saved share while the panels have their default heights. */
function renderedBoundary(handle: HTMLElement): number {
  const column = handle.parentElement!.getBoundingClientRect();
  const { top, height } = handle.getBoundingClientRect();
  return ((top - column.top) / (column.height - height)) * 100;
}

function scopeExists(budget: BudgetDTO, scope: Scope | null): boolean {
  if (!scope) return true;
  switch (scope.kind) {
    case 'account':
      return budget.accounts.some((a) => a.id === scope.id);
    case 'fund':
      return budget.funds.some((f) => f.id === scope.id);
  }
}
