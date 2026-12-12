import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { SessionService } from '../auth/session';
import { TranslationKey, translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { InitialAllocation } from '../shared/allocation-models';
import { httpErrorMessage } from '../shared/http-error';
import { LedgerService } from '../shared/ledger';
import { CreateLedgerCommand } from '../shared/models';
import { formatMoney, hasAtMostTwoDecimals } from '../shared/money';
import { PreferencesService } from '../shared/preferences';
import { AllocateStep } from './allocate-step';
import {
  AllocationPlan,
  leftover,
  planAllocations,
  toInitialAllocations,
} from './initial-allocation';

type CreateLedgerBody = CreateLedgerCommand & { initialAllocations: InitialAllocation[] };

type Step = number;

const maxNameLength = 100;
const allocateStep = 4;

interface FundForm {
  id: number;
  name: string;
}

interface BudgetForm {
  name: string;
  funds: FundForm[];
}

interface AccountForm {
  name: string;
  amount: number | null;
  currency: string;
}

let fundSeq = 0;

const blankFund = (name = ''): FundForm => ({ id: ++fundSeq, name });

const defaultBudgets = (): BudgetForm[] => [
  {
    name: translate('wizard.default.budget'),
    funds: [
      translate('wizard.default.rent'),
      translate('wizard.default.utilities'),
      translate('wizard.default.food'),
      translate('wizard.default.entertainment'),
      translate('wizard.default.savings'),
    ].map((name) => blankFund(name)),
  },
];

const defaultAccounts = (currency: string): AccountForm[] => [
  { name: translate('wizard.default.cash'), amount: 256, currency },
  { name: translate('wizard.default.mainAccount'), amount: 2048, currency },
  { name: translate('wizard.default.savingsAccount'), amount: 4096, currency },
];

const stepLabels: readonly TranslationKey[] = [
  'wizard.step.ledger',
  'wizard.step.budgets',
  'wizard.step.accounts',
  'wizard.step.allocate',
];

@Component({
  selector: 'app-new-ledger',
  imports: [AllocateStep, FormsModule, RouterLink, TranslatePipe],
  templateUrl: './new-ledger.html',
  styleUrl: './new-ledger.scss',
})
export class NewLedger {
  private readonly ledgers = inject(LedgerService);
  private readonly router = inject(Router);
  private readonly prefs = inject(PreferencesService);
  private readonly session = inject(SessionService);
  protected readonly defaultCurrency = this.prefs.defaultCurrency();

  protected readonly maxNameLength = maxNameLength;
  protected readonly currencyOptions = this.prefs.currencyOptions;
  protected readonly stepLabels = stepLabels;
  protected readonly formatMoney = formatMoney;

  protected readonly step = signal<Step>(1);
  protected readonly lastStep = computed(() => this.stepLabels.length);
  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected readonly hasLedgers = computed(() => (this.ledgers.ledgerList()?.length ?? 0) > 0);

  protected signOut(): void {
    this.session.signOut();
  }

  protected readonly ledgerName = signal(translate('wizard.default.ledger'));
  private nameEdited = false;

  protected readonly budgets = signal<BudgetForm[]>(defaultBudgets());
  protected readonly accounts = signal<AccountForm[]>(defaultAccounts(this.defaultCurrency));
  protected readonly plans = signal<AllocationPlan[]>([]);

  constructor() {
    this.ledgers.refreshLedgers();
    effect(() => {
      if (this.hasLedgers() && !this.nameEdited) this.ledgerName.set('');
    });
  }

  protected setLedgerName(name: string): void {
    this.nameEdited = true;
    this.ledgerName.set(name);
  }

  protected toggleTheme(): void {
    this.prefs.cycleTheme();
  }

  protected goTo(step: Step): void {
    this.error.set('');
    if (step === allocateStep) {
      this.plans.set(planAllocations(this.budgets(), this.accounts(), this.plans()));
    }
    this.step.set(step);
  }

  protected back(): void {
    this.goTo(Math.max(1, this.step() - 1));
  }

  protected next(): void {
    const problem = this.validate(this.step());
    if (problem) {
      this.error.set(problem);
      return;
    }
    if (this.step() >= this.lastStep()) {
      this.submit();
    } else {
      this.goTo(this.step() + 1);
    }
  }

  protected addBudget(): void {
    const funds = [blankFund()];
    this.budgets.update((list) => [...list, { name: '', funds }]);
  }

  protected removeBudget(index: number): void {
    this.budgets.update((list) => (list.length > 1 ? list.filter((_, i) => i !== index) : list));
  }

  protected addFund(budget: BudgetForm): void {
    budget.funds = [...budget.funds, blankFund()];
    this.touchBudgets();
  }

  protected removeFund(budget: BudgetForm, index: number): void {
    budget.funds = budget.funds.filter((_, i) => i !== index);
    this.touchBudgets();
  }

  protected touchBudgets(): void {
    this.budgets.update((list) => [...list]);
  }

  protected addAccount(): void {
    this.accounts.update((list) => [
      ...list,
      { name: '', amount: 0, currency: this.defaultCurrency },
    ]);
  }

  protected removeAccount(index: number): void {
    this.accounts.update((list) => list.filter((_, i) => i !== index));
  }

  private validate(step: Step): string {
    if (step === 1) {
      return this.ledgerName().trim() ? '' : translate('wizard.err.ledgerName');
    }
    if (step === 2) {
      const budgets = this.budgets();
      if (budgets.some((b) => !b.name.trim())) return translate('wizard.err.budgetName');
      for (const budget of budgets) {
        if (budget.funds.length === 0) {
          return translate('wizard.err.addFund', { name: budget.name.trim() });
        }
        if (budget.funds.some((f) => !f.name.trim())) return translate('error.fundName');
        if (new Set(budget.funds.map((f) => f.name.trim())).size !== budget.funds.length) {
          return translate('wizard.err.uniqueFunds');
        }
      }
      return '';
    }
    if (step === 3) {
      if (this.accounts().some((a) => !a.name.trim())) return translate('wizard.err.accountName');
      if (this.accounts().some((a) => a.amount === null || !hasAtMostTwoDecimals(a.amount))) {
        return translate('wizard.err.accountBalance');
      }
      return '';
    }
    if (step !== allocateStep) return '';
    for (const plan of this.plans()) {
      if (plan.total <= 0) continue;
      const amounts = Object.values(plan.amounts);
      if (amounts.some((a) => a !== null && (a < 0 || !hasAtMostTwoDecimals(a)))) {
        return translate('wizard.err.negative');
      }
      const left = leftover(plan.total, plan.amounts);
      const currency = plan.currency;
      if (left > 0) {
        return translate('wizard.err.allocateAll', { currency, amount: formatMoney(left, currency) });
      }
      if (left < 0) {
        return translate('wizard.err.tooMuch', { currency, amount: formatMoney(-left, currency) });
      }
    }
    return '';
  }

  private buildCommand(): CreateLedgerBody {
    return {
      initialAllocations: toInitialAllocations(this.budgets(), this.plans()),
      name: this.ledgerName().trim(),
      budgets: this.budgets().map((budget) => ({
        name: budget.name.trim(),
        funds: budget.funds.map((f) => ({ name: f.name.trim() })),
      })),
      accounts: this.accounts().map((a) => ({
        name: a.name.trim(),
        initialBalance: { amount: a.amount ?? 0, currency: a.currency },
      })),
    };
  }

  private submit(): void {
    if (this.submitting()) return;
    this.error.set('');
    this.submitting.set(true);
    this.ledgers.createLedger(this.buildCommand()).subscribe({
      next: (id) => {
        this.ledgers.setCurrentLedgerId(id);
        this.ledgers.refreshLedgers();
        this.ledgers.requestReload();
        this.router.navigateByUrl('/dashboard');
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(
          httpErrorMessage(response, {
            invalid: translate('error.invalidDetails'),
            fallback: translate('wizard.err.fallback'),
          }),
        );
      },
    });
  }
}
