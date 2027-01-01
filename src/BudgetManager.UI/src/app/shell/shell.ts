import { CdkScrollable } from '@angular/cdk/scrolling';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  ActivatedRoute,
  NavigationEnd,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { AddAccount } from '../add-account/add-account';
import { AllocateFunds } from '../allocate-funds/allocate-funds';
import { AllocationTemplates } from '../allocation-templates/allocation-templates';
import { AuthService } from '../auth/auth';
import { SessionService } from '../auth/session';
import { ConfirmDeleteBudget } from '../dashboard/confirm-delete-budget/confirm-delete-budget';
import { ConfirmDelete } from '../dashboard/confirm-delete/confirm-delete';
import { ConfirmDeleteFund } from '../dashboard/confirm-delete-fund/confirm-delete-fund';
import { ConfirmDeletePosition } from '../dashboard/confirm-delete-position/confirm-delete-position';
import { DemoService } from '../demo/demo';
import { SwitchProfile } from '../demo/switch-profile/switch-profile';
import { Exchange } from '../exchange/exchange';
import { FundForm } from '../fund-form/fund-form';
import { FundTransfer } from '../fund-transfer/fund-transfer';
import { LANGUAGES, TranslationKey, currentLocale, isLanguage, translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { NewTransaction } from '../new-transaction/new-transaction';
import { ClosePosition } from '../position/close-position';
import { PositionDetails } from '../position/position-details';
import { PositionForm } from '../position/position-form';
import { RenameBudget } from '../rename-budget/rename-budget';
import { formatDate, toIso } from '../shared/date';
import { ArchivedToggle } from '../shared/archived-toggle';
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { MenuButton, MenuEntry } from '../shared/menu-button';
import { pickable } from '../shared/models';
import { balanceLines, sumBalances } from '../shared/money';
import { PreferencesService } from '../shared/preferences';
import { PrivateModeToggle } from '../shared/private-mode-toggle';
import { ActiveDialog, UiActions } from '../shared/ui-actions';
import { UiState } from '../shared/ui-state';
import { Viewport } from '../shared/viewport';
import { Transfer } from '../transfer/transfer';
import { BalanceCard } from './balance-card/balance-card';

const newMenuDialogs: Record<string, ActiveDialog> = {
  income: { kind: 'transaction', initialKind: 'income' },
  expense: { kind: 'transaction', initialKind: 'expense' },
  transfer: { kind: 'transfer' },
  exchange: { kind: 'exchange' },
  allocate: { kind: 'allocate' },
  investment: { kind: 'positionForm' },
  fundTransfer: { kind: 'fundTransfer' },
  account: { kind: 'account' },
  fund: { kind: 'fund' },
};

@Component({
  selector: 'app-shell',
  imports: [
    AddAccount,
    AllocateFunds,
    AllocationTemplates,
    ArchivedToggle,
    BalanceCard,
    CdkScrollable,
    ClosePosition,
    ConfirmDelete,
    ConfirmDeleteBudget,
    ConfirmDeleteFund,
    ConfirmDeletePosition,
    Exchange,
    FundForm,
    FundTransfer,
    MenuButton,
    NewTransaction,
    PositionDetails,
    PositionForm,
    PrivateModeToggle,
    RenameBudget,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    SwitchProfile,
    TranslatePipe,
    Transfer,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly prefs = inject(PreferencesService);
  private readonly session = inject(SessionService);
  protected readonly budget = inject(BudgetService);
  protected readonly store = inject(BudgetStore);
  protected readonly ui = inject(UiActions);
  protected readonly viewport = inject(Viewport);

  protected readonly user = this.auth.user;
  protected readonly initials = computed(() => initialsOf(this.user()?.name ?? ''));
  protected readonly theme = this.prefs.theme;
  protected readonly themeLabel = computed(() =>
    translate('theme.current', { theme: translate(themeNames[this.theme()]) }),
  );
  protected readonly language = this.prefs.language;
  protected readonly languageItems: MenuEntry[] = LANGUAGES.map(({ value, name }) => ({
    type: 'item',
    id: value,
    label: name,
  }));
  protected readonly languageLabel = computed(() =>
    translate('language.current', {
      language: LANGUAGES.find(({ value }) => value === this.language())?.name ?? '',
    }),
  );
  protected readonly showClosed = inject(UiState).persisted('budgets.showClosed', false);
  protected readonly menuOpen = signal(false);
  protected readonly switchingProfile = signal(false);
  protected readonly demo = inject(DemoService).demo;
  protected readonly demoEnd = computed(() => {
    const expiresAt = this.demo()?.expiresAt;
    if (!expiresAt) return null;
    const end = new Date(expiresAt);
    const day = formatDate(toIso(end.toLocaleDateString('sv-SE')));
    return `${day}, ${end.toLocaleTimeString(currentLocale(), { hour: '2-digit', minute: '2-digit' })}`;
  });

  protected readonly budgets = computed(() => {
    const current = this.budget.currentBudgetId();
    return (this.budget.budgetList() ?? [])
      .map((budget) => ({
        id: budget.id,
        name: budget.name,
        current: budget.id === current,
        closed: !!budget.successorId,
        lines: balanceLines(budget.balance),
      }))
      .filter((budget) => this.showClosed() || !budget.closed || budget.current);
  });

  protected readonly closedCount = computed(
    () => (this.budget.budgetList() ?? []).filter((budget) => budget.successorId).length,
  );

  protected readonly allBudgets = computed(() => {
    const open = (this.budget.budgetList() ?? []).filter((budget) => !budget.successorId);
    if (open.length < 2) return null;
    return { lines: balanceLines(sumBalances(open.map((budget) => budget.balance))) };
  });

  protected readonly successorName = computed(() => {
    const successorId = this.store.budget()?.successorId;
    return this.budget.budgetList()?.find((budget) => budget.id === successorId)?.name ?? null;
  });

  private readonly activeAccountCount = computed(() => pickable(this.store.accounts()).length);
  private readonly noAccount = computed(() =>
    this.activeAccountCount() === 0 ? translate('new.addAccountFirst') : null,
  );

  protected readonly budgetItems = computed<MenuEntry[]>(() => [
    { type: 'item', id: 'rename', label: translate('shell.renameBudget') },
    { type: 'item', id: 'close', label: translate('shell.closeBudget'), disabledReason: this.noAccount() },
    { type: 'item', id: 'delete', label: translate('shell.deleteBudget') },
  ]);

  protected readonly newItems = computed<MenuEntry[]>(() => {
    const noAccount = this.noAccount();
    const allocatable = this.store.totals().some((t) => t.unallocated > 0);
    return [
      { type: 'item', id: 'income', label: translate('common.income'), disabledReason: noAccount },
      { type: 'item', id: 'expense', label: translate('common.expense'), disabledReason: noAccount },
      {
        type: 'item',
        id: 'transfer',
        label: translate('new.transfer'),
        disabledReason: this.activeAccountCount() < 2 ? translate('new.needsTwoAccounts') : null,
      },
      { type: 'item', id: 'exchange', label: translate('new.exchange'), disabledReason: noAccount },
      { type: 'separator' },
      {
        type: 'item',
        id: 'allocate',
        label: translate('new.allocate'),
        disabledReason: allocatable ? null : translate('new.nothingUnallocated'),
      },
      {
        type: 'item',
        id: 'investment',
        label: translate('new.investment'),
        disabledReason: noAccount ?? (pickable(this.store.funds()).length === 0 ? translate('new.addFundFirst') : null),
      },
      {
        type: 'item',
        id: 'fundTransfer',
        label: translate('new.fundTransfer'),
        disabledReason: pickable(this.store.funds()).length < 2 ? translate('new.needsTwoFunds') : null,
      },
      { type: 'separator' },
      { type: 'item', id: 'account', label: translate('common.account') },
      { type: 'item', id: 'fund', label: translate('common.fund') },
    ];
  });

  protected readonly title = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      startWith(null),
      map(() => {
        let route = this.route;
        while (route.firstChild) route = route.firstChild;
        /*
         * `snapshot` can be momentarily undefined for a child route that is still activating when the `startWith(null)` seed runs during shell construction; guard so change detection (and the router-outlet that follows in the template) is not aborted.
         * The title fills in on NavigationEnd.
         */
        return (route.snapshot?.data?.['title'] as TranslationKey | undefined) ?? null;
      }),
    ),
    { initialValue: null },
  );

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.menuOpen.set(false));

    effect(() => {
      this.budget.reloadTick();
      untracked(() => this.budget.refreshBudgets());
    });
  }

  protected onNew(id: string): void {
    const dialog = newMenuDialogs[id];
    if (dialog) this.ui.open(dialog);
  }

  /** Returns from a dialog of an investment to its details; without one just closes. */
  protected showPosition(id: string | undefined): void {
    if (id) this.ui.open({ kind: 'position', id });
    else this.ui.close();
  }

  protected onBudgetAction(id: string): void {
    this.menuOpen.set(false);
    const budget = this.store.budget();
    if (id === 'rename' && budget) this.ui.open({ kind: 'renameBudget', budget });
    if (id === 'close') this.router.navigateByUrl('/close-budget');
    if (id === 'delete' && budget) this.ui.open({ kind: 'deleteBudget', budget });
  }

  protected pickBudget(id: string): void {
    this.menuOpen.set(false);
    if (id !== this.budget.currentBudgetId()) {
      const name = this.budget.budgetList()?.find((budget) => budget.id === id)?.name ?? null;
      this.budget.setCurrentBudgetId(id);
      this.budget.currentBudgetName.set(name);
    }
    this.router.navigateByUrl('/dashboard');
  }

  protected toggleTheme(): void {
    this.prefs.cycleTheme();
  }

  protected changeLanguage(id: string): void {
    if (isLanguage(id)) this.prefs.setLanguage(id);
  }

  protected signOut(): void {
    this.ui.close();
    this.session.signOut();
  }
}

const themeNames = {
  system: 'theme.system',
  light: 'theme.light',
  dark: 'theme.dark',
} as const satisfies Record<string, TranslationKey>;

function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/)
    .filter(Boolean);
  if (parts.length === 0) return '?';
  const letters =
    parts.length === 1 ? parts[0].slice(0, 2) : parts[0][0] + parts[parts.length - 1][0];
  return letters.toUpperCase();
}
