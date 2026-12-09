import { Component, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { TranslationKey } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import {
  DashboardLayout,
  DropTarget,
  MAX_DASHBOARD_COLUMNS,
  PanelName,
  movePanel,
  resizeShares,
} from '../shared/dashboard-layout';
import { LedgerStore } from '../shared/ledger-store';
import { LedgerDTO } from '../shared/models';
import { PageStatus } from '../shared/page-status';
import { PreferencesService } from '../shared/preferences';
import { UiState } from '../shared/ui-state';
import { Viewport } from '../shared/viewport';
import { BalanceCard } from '../shell/balance-card/balance-card';
import { AccountsPanel } from './accounts-panel/accounts-panel';
import { BudgetsPanel } from './budget-panel/budgets-panel';
import { Scope } from './dashboard-data';
import { TransactionsPanel } from './transactions-panel/transactions-panel';

const panelLabels: Record<PanelName, TranslationKey> = {
  accounts: 'accounts.title',
  budgets: 'budgets.title',
  transactions: 'tx.title',
};

/* The edge of a column, in pixels, where a dragged panel opens a new column instead of joining this one. */
const NEW_COLUMN_EDGE = 48;
const KEY_STEP = 2;

@Component({
  selector: 'app-dashboard',
  imports: [AccountsPanel, BalanceCard, BudgetsPanel, PageStatus, TransactionsPanel, TranslatePipe],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
})
export class Dashboard {
  protected readonly store = inject(LedgerStore);
  protected readonly viewport = inject(Viewport);
  private readonly prefs = inject(PreferencesService);

  protected readonly scope = signal<Scope | null>(null);

  protected readonly panelLabels = panelLabels;
  protected readonly tabs: { id: PanelName; label: TranslationKey }[] = [
    { id: 'accounts', label: panelLabels.accounts },
    { id: 'budgets', label: panelLabels.budgets },
    { id: 'transactions', label: panelLabels.transactions },
  ];
  protected readonly tab = signal<PanelName>('accounts');

  protected readonly layout = linkedSignal(() => this.prefs.preferences().dashboard);
  protected readonly dragged = signal<PanelName | null>(null);
  protected readonly target = signal<DropTarget | null>(null);

  private readonly uiState = inject(UiState);
  private restoredFor: string | null = null;

  constructor() {
    effect(() => {
      const ledger = this.store.ledger();
      const scope = this.scope();
      if (!ledger) return;
      untracked(() => {
        const key = `scope.${ledger.id}`;
        if (this.restoredFor !== ledger.id) {
          this.restoredFor = ledger.id;
          const saved = this.uiState.read<Scope>(key);
          this.scope.set(saved && scopeExists(ledger, saved) ? saved : null);
        } else if (!scopeExists(ledger, scope)) {
          this.scope.set(null);
        } else {
          this.uiState.write(key, scope);
        }
      });
    });
  }

  /** Lets a panel be dragged only by its head, so lists, buttons and fields inside it keep working. */
  protected arm(event: PointerEvent): void {
    const slot = event.currentTarget as HTMLElement;
    const target = event.target as Element;
    slot.draggable =
      !this.viewport.phone() &&
      !!target.closest('.card-head') &&
      !target.closest('button, a, input, select, textarea');
  }

  protected dragStart(event: DragEvent, name: PanelName): void {
    event.dataTransfer?.setData('text/plain', name);
    if (event.dataTransfer) event.dataTransfer.effectAllowed = 'move';
    this.dragged.set(name);
  }

  protected dragEnd(event: DragEvent): void {
    (event.currentTarget as HTMLElement).draggable = false;
    this.dragged.set(null);
    this.target.set(null);
  }

  protected dragOver(event: DragEvent, column: number): void {
    if (!this.dragged()) return;
    const element = event.currentTarget as HTMLElement;
    const rect = element.getBoundingClientRect();
    const edge =
      this.layout().columns.length < MAX_DASHBOARD_COLUMNS ? Math.min(NEW_COLUMN_EDGE, rect.width / 5) : 0;
    let target: DropTarget;
    if (event.clientX < rect.left + edge) target = { newColumn: column };
    else if (event.clientX > rect.right - edge) target = { newColumn: column + 1 };
    else {
      const slots = [...element.querySelectorAll<HTMLElement>(':scope > .dash-slot')];
      const index = slots.findIndex((slot) => {
        const box = slot.getBoundingClientRect();
        return event.clientY < box.top + box.height / 2;
      });
      target = { column, index: index === -1 ? slots.length : index };
    }
    event.preventDefault();
    if (event.dataTransfer) event.dataTransfer.dropEffect = 'move';
    if (JSON.stringify(target) !== JSON.stringify(this.target())) this.target.set(target);
  }

  protected dragLeave(event: DragEvent): void {
    const dash = event.currentTarget as HTMLElement;
    if (!dash.contains(event.relatedTarget as Node | null)) this.target.set(null);
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    const name = this.dragged();
    const target = this.target();
    this.dragged.set(null);
    this.target.set(null);
    if (!name || !target) return;
    this.save(movePanel(this.layout(), name, target));
  }

  protected dropBefore(column: number, index: number): boolean {
    const target = this.target();
    return !!target && 'column' in target && target.column === column && target.index === index;
  }

  protected dropColumn(column: number): boolean {
    const target = this.target();
    return !!target && 'newColumn' in target && target.newColumn === column;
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
    const boundary = this.shares(column, panel)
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
    if (JSON.stringify(layout) !== JSON.stringify(this.prefs.preferences().dashboard)) {
      this.prefs.setDashboard(layout);
    }
  }
}

function scopeExists(ledger: LedgerDTO, scope: Scope | null): boolean {
  if (!scope) return true;
  switch (scope.kind) {
    case 'account':
      return ledger.accounts.some((a) => a.id === scope.id);
    case 'budget':
      return ledger.budgets.some((b) => b.id === scope.id);
    case 'fund':
      return ledger.budgets.some((b) => b.funds.some((f) => f.id === scope.id));
  }
}
