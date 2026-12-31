import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, computed, effect, inject, signal, viewChildren } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { SessionService } from '../auth/session';
import { TranslationKey, translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { InitialFundAmount } from '../shared/allocation-models';
import { httpErrorMessage } from '../shared/http-error';
import { BudgetService } from '../shared/budget';
import { BudgetDTO, BudgetDefaults, CloseBudgetCommand, CreateBudgetCommand, pickable } from '../shared/models';
import { balanceLines, formatMoney, hasAtMostTwoDecimals } from '../shared/money';
import { PreferencesService } from '../shared/preferences';
import { PrivateModeToggle } from '../shared/private-mode-toggle';
import { AllocateStep } from './allocate-step';
import {
  AllocationPlan,
  leftover,
  planAllocations,
  toInitialFundAmounts,
  withoutFund,
} from './initial-allocation';

type CreateBudgetBody = CreateBudgetCommand & { initialFundAmounts: InitialFundAmount[] };

type Step = number;

const maxNameLength = 100;
const allocateStep = 4;

interface FundForm {
  name: string;
  continuedFundId: string | null;
}

interface AccountForm {
  name: string;
  amount: number | null;
  currency: string;
}

const blankFund = (name = ''): FundForm => ({ name, continuedFundId: null });

const stepLabels: readonly TranslationKey[] = [
  'wizard.step.budget',
  'wizard.step.funds',
  'wizard.step.accounts',
  'wizard.step.allocate',
];

@Component({
  selector: 'app-new-budget',
  imports: [AllocateStep, FormsModule, PrivateModeToggle, RouterLink, TranslatePipe],
  templateUrl: './new-budget.html',
  styleUrl: './new-budget.scss',
})
export class NewBudget {
  private readonly budgets = inject(BudgetService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly prefs = inject(PreferencesService);
  private readonly session = inject(SessionService);
  protected readonly defaultCurrency = this.prefs.defaultCurrency();

  protected readonly maxNameLength = maxNameLength;
  protected readonly currencyOptions = this.prefs.currencyOptions;
  protected readonly stepLabels = stepLabels;
  protected readonly formatMoney = formatMoney;

  protected readonly closing = !!this.route.snapshot.data['closing'];
  protected readonly closedBudget = signal<BudgetDTO | null>(null);
  protected readonly closedAccounts = computed(() =>
    pickable(this.closedBudget()?.accounts ?? []).map((account) => ({
      name: account.name,
      lines: balanceLines(account.balance),
    })),
  );

  protected readonly step = signal<Step>(1);
  protected readonly lastStep = computed(() => this.stepLabels.length);
  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected readonly hasBudgets = computed(() => (this.budgets.budgetList()?.length ?? 0) > 0);

  protected signOut(): void {
    this.session.signOut();
  }

  protected readonly loading = signal(true);
  protected readonly budgetName = signal('');
  private nameEdited = false;

  protected readonly funds = signal<FundForm[]>([blankFund()]);
  protected readonly accounts = signal<AccountForm[]>([this.blankAccount()]);
  private readonly balanceInputs = viewChildren<ElementRef<HTMLInputElement>>('balanceInput');
  protected readonly plans = signal<AllocationPlan[]>([]);

  constructor() {
    this.budgets.refreshBudgets();
    if (this.closing) {
      this.loadClosing();
    } else {
      this.budgets.getDefaults().subscribe({
        next: (defaults) => this.applyDefaults(defaults),
        error: () => this.loading.set(false),
      });
    }
    effect(() => {
      if (this.hasBudgets() && !this.nameEdited) this.budgetName.set('');
    });
  }

  private loadClosing(): void {
    const id = this.budgets.currentBudgetId();
    if (!id) {
      this.leaveClosing();
      return;
    }
    this.budgets.getBudget(id).subscribe({
      next: (budget) => {
        if (budget.successorId) {
          this.leaveClosing();
          return;
        }
        this.setClosedBudget(budget);
        this.funds.set(pickable(budget.funds).map(({ id, name }) => ({ name, continuedFundId: id })));
        this.loading.set(false);
      },
      error: () => this.leaveClosing(),
    });
  }

  private setClosedBudget(budget: BudgetDTO): void {
    this.closedBudget.set(budget);
    this.accounts.set(
      pickable(budget.accounts).flatMap(({ name, balance }) =>
        Object.entries(balance).map(([currency, amount]) => ({ name, amount, currency })),
      ),
    );
  }

  /* The budget may have changed or been closed since the wizard loaded it. A fund that is no longer active stays as a new one. */
  private reloadClosing(id: string): void {
    this.budgets
      .getBudget(id)
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: (budget) => {
          if (budget.successorId) {
            this.leaveClosing();
            return;
          }
          this.setClosedBudget(budget);
          const active = new Set<string | null>(pickable(budget.funds).map((fund) => fund.id));
          this.funds.update((list) =>
            list.map((fund) => (active.has(fund.continuedFundId) ? fund : blankFund(fund.name))),
          );
          this.plans.set(planAllocations(this.accounts(), this.plans()));
        },
        error: () => undefined,
      });
  }

  private leaveClosing(): void {
    this.budgets.requestReload();
    this.router.navigateByUrl('/dashboard');
  }

  private applyDefaults(defaults: BudgetDefaults): void {
    if (!this.hasBudgets()) this.budgetName.set(defaults.name);
    if (defaults.funds.length > 0) {
      this.funds.set(defaults.funds.map((name) => blankFund(name)));
    }
    if (defaults.accounts.length > 0) {
      this.accounts.set(defaults.accounts.map((name) => this.blankAccount(name)));
    }
    this.loading.set(false);
  }

  private blankAccount(name = ''): AccountForm {
    return { name, amount: null, currency: this.defaultCurrency };
  }

  protected setBudgetName(name: string): void {
    this.nameEdited = true;
    this.budgetName.set(name);
  }

  protected toggleTheme(): void {
    this.prefs.cycleTheme();
  }

  protected goTo(step: Step): void {
    this.error.set('');
    if (step === allocateStep) {
      this.plans.set(planAllocations(this.accounts(), this.plans()));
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

  protected addFund(): void {
    this.funds.update((list) => [...list, blankFund()]);
  }

  protected removeFund(index: number): void {
    this.funds.update((list) => list.filter((_, i) => i !== index));
    this.plans.update((plans) => withoutFund(plans, index));
  }

  protected addAccount(): void {
    this.accounts.update((list) => [...list, this.blankAccount()]);
  }

  protected removeAccount(index: number): void {
    this.accounts.update((list) => list.filter((_, i) => i !== index));
  }

  private validate(step: Step): string {
    if (step === 1) {
      return this.budgetName().trim() ? '' : translate('wizard.err.budgetName');
    }
    if (step === 2) {
      const funds = this.funds();
      if (funds.length === 0) return translate('wizard.err.addFund');
      if (funds.some((f) => !f.name.trim())) return translate('error.fundName');
      if (new Set(funds.map((f) => f.name.trim())).size !== funds.length) {
        return translate('wizard.err.uniqueFunds');
      }
      return '';
    }
    if (step === 3) {
      if (this.accounts().some((a) => !a.name.trim())) return translate('wizard.err.accountName');
      if (this.balanceInputs().some((input) => input.nativeElement.validity.badInput)) {
        return translate('account.invalidBalance');
      }
      if (this.accounts().some((a) => a.amount !== null && !hasAtMostTwoDecimals(a.amount))) {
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

  private buildCommand(): CreateBudgetBody {
    const funds = this.funds().map((f) => ({ name: f.name.trim() }));
    return {
      initialFundAmounts: toInitialFundAmounts(funds, this.plans()),
      name: this.budgetName().trim(),
      funds,
      accounts: this.accounts().map((a) => ({
        name: a.name.trim(),
        initialBalance: { amount: a.amount ?? 0, currency: a.currency },
      })),
    };
  }

  private buildCloseCommand(): CloseBudgetCommand {
    const funds = this.funds().map((f) => ({ ...f, name: f.name.trim() }));
    return {
      successorName: this.budgetName().trim(),
      funds,
      initialFundAmounts: toInitialFundAmounts(funds, this.plans()),
    };
  }

  private submit(): void {
    if (this.submitting()) return;
    this.error.set('');
    this.submitting.set(true);
    const closed = this.closedBudget();
    const request = closed
      ? this.budgets.closeBudget(closed.id, this.buildCloseCommand())
      : this.budgets.createBudget(this.buildCommand());
    request.subscribe({
      next: (id) => {
        this.budgets.setCurrentBudgetId(id);
        this.budgets.refreshBudgets();
        this.budgets.requestReload();
        this.router.navigateByUrl('/dashboard');
      },
      error: (response: HttpErrorResponse) => {
        if (closed) {
          this.budgets.requestReload();
          this.reloadClosing(closed.id);
        } else {
          this.submitting.set(false);
        }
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
