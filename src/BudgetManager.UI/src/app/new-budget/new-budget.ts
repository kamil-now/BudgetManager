import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, computed, effect, inject, signal, viewChild, viewChildren } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, concatMap, finalize, forkJoin, map, of } from 'rxjs';
import { SessionService } from '../auth/session';
import { TranslationKey, translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { InitialFundAmount } from '../shared/allocation-models';
import { httpErrorMessage } from '../shared/http-error';
import { InvestmentIcon } from '../shared/investment-icon';
import { StepDraft } from '../shared/allocation-steps/allocation-steps';
import { BudgetService } from '../shared/budget';
import {
  AllocationTemplateDTO,
  BudgetDTO,
  BudgetDefaults,
  CloseBudgetCommand,
  CreateBudgetCommand,
  pickable,
} from '../shared/models';
import { balanceLines, formatMoney, hasAtMostTwoDecimals } from '../shared/money';
import { PreferencesService } from '../shared/preferences';
import { PrivateModeToggle } from '../shared/private-mode-toggle';
import { AllocateStep } from './allocate-step';
import {
  AllocationPlan,
  PlanFund,
  leftover,
  planAllocations,
  toInitialFundAmounts,
  withoutFund,
} from './initial-allocation';
import {
  SuccessorDraft,
  draftSteps,
  fundNames,
  fundNeeds,
  investmentProblem,
  lostTemplates,
  successorAmounts,
  successorFunds,
  successorProblem,
} from './successor-allocation';
import { SuccessorAllocationStep } from './successor-allocation-step';

type CreateBudgetBody = CreateBudgetCommand & { initialFundAmounts: InitialFundAmount[] };

type Step = 'budget' | 'funds' | 'accounts' | 'allocate';

const maxNameLength = 100;

interface AccountForm {
  name: string;
  amount: number | null;
  currency: string;
}

const stepLabels: Record<Step, TranslationKey> = {
  budget: 'wizard.step.budget',
  funds: 'wizard.step.funds',
  accounts: 'wizard.step.accounts',
  allocate: 'wizard.step.allocate',
};
const closeStepLabels: Record<Step, TranslationKey> = {
  ...stepLabels,
  budget: 'wizard.step.newBudget',
  allocate: 'wizard.step.funds',
};
const createSteps: readonly Step[] = ['budget', 'funds', 'accounts', 'allocate'];
/* The funds of a successor come from its allocation steps. */
const closeSteps: readonly Step[] = ['budget', 'accounts', 'allocate'];

@Component({
  selector: 'app-new-budget',
  imports: [
    AllocateStep,
    FormsModule,
    InvestmentIcon,
    PrivateModeToggle,
    RouterLink,
    SuccessorAllocationStep,
    TranslatePipe,
  ],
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
  protected readonly formatMoney = formatMoney;

  protected readonly closing = !!this.route.snapshot.data['closing'];
  protected readonly closedBudget = signal<BudgetDTO | null>(null);
  private readonly activeAccounts = computed(() => pickable(this.closedBudget()?.accounts ?? []));
  protected readonly closedAccounts = computed(() =>
    this.activeAccounts().map((account) => ({
      id: account.id,
      name: account.name,
      isInvestmentAccount: account.isInvestmentAccount,
      lines: balanceLines(account.balance),
    })),
  );
  /* By id, so that the choice survives a reload of the budget. */
  protected readonly excludedIds = signal<ReadonlySet<string>>(new Set());
  private readonly keptAccounts = computed(() =>
    this.activeAccounts().filter((account) => !this.excludedIds().has(account.id)),
  );
  private readonly openPositions = computed(() =>
    (this.closedBudget()?.positions ?? []).filter((position) => !position.isClosed),
  );
  protected readonly lostInvestments = computed(() =>
    this.openPositions()
      .filter((position) => this.excludedIds().has(position.accountId))
      .map((position) => position.name),
  );

  protected readonly stepLabels = this.closing ? closeStepLabels : stepLabels;
  protected readonly steps = this.closing ? closeSteps : createSteps;
  protected readonly step = signal<Step>('budget');
  protected readonly stepNumber = computed(() => this.steps.indexOf(this.step()) + 1);
  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected readonly hasBudgets = computed(() => (this.budgets.budgetList()?.length ?? 0) > 0);

  protected signOut(): void {
    this.session.signOut();
  }

  protected readonly loading = signal(true);
  protected readonly budgetName = signal('');
  private nameEdited = false;

  protected readonly funds = signal<PlanFund[]>([{ name: '' }]);
  protected readonly accounts = signal<AccountForm[]>([this.blankAccount()]);
  private readonly balanceInputs = viewChildren<ElementRef<HTMLInputElement>>('balanceInput');
  protected readonly plans = signal<AllocationPlan[]>([]);
  private readonly successorStep = viewChild(SuccessorAllocationStep);

  private readonly templates = signal<AllocationTemplateDTO[]>([]);
  protected readonly drafts = signal<SuccessorDraft[]>([]);
  /* The last steps of each currency that had money, so that they come back with an account that is included again. */
  private readonly fundedSteps = new Map<string, StepDraft[]>();
  protected readonly activeFunds = computed(() => pickable(this.closedBudget()?.funds ?? []));
  private readonly successorFunds = computed(() => successorFunds(fundNames(this.drafts()), this.activeFunds()));
  protected readonly lostTemplates = computed(() => lostTemplates(this.templates(), this.successorFunds()));
  protected readonly fundNeeds = computed(() =>
    fundNeeds(
      this.openPositions().filter((position) => !this.excludedIds().has(position.accountId)),
      this.activeFunds(),
    ),
  );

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
    this.fetchClosing(id).subscribe({
      next: ({ budget, templates }) => {
        if (budget.successorId) {
          this.leaveClosing();
          return;
        }
        this.setClosedBudget(budget, templates);
        this.loading.set(false);
      },
      error: () => this.leaveClosing(),
    });
  }

  private fetchClosing(id: string) {
    return forkJoin({
      budget: this.budgets.getBudget(id),
      templates: this.budgets.getAllocationTemplates(id),
    });
  }

  private setClosedBudget(budget: BudgetDTO, templates: AllocationTemplateDTO[]): void {
    this.closedBudget.set(budget);
    this.templates.set(templates);
  }

  protected toggleAccount(id: string): void {
    this.error.set('');
    this.excludedIds.update((ids) => {
      const next = new Set(ids);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  /* The budget may have changed or been closed since the wizard loaded it. */
  private reloadClosing(id: string): void {
    this.fetchClosing(id)
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: ({ budget, templates }) => {
          if (budget.successorId) {
            this.leaveClosing();
            return;
          }
          this.setClosedBudget(budget, templates);
          this.refreshDrafts();
        },
        error: () => undefined,
      });
  }

  private refreshDrafts(): void {
    const balances = this.keptAccounts().flatMap(({ balance }) =>
      Object.entries(balance).map(([currency, amount]) => ({ amount, currency })),
    );
    const funds = this.activeFunds().map((fund) => fund.name);
    for (const { currency, total, steps } of this.drafts()) {
      if (total > 0) this.fundedSteps.set(currency, steps);
    }
    this.drafts.set(draftSteps(balances, this.drafts(), this.fundedSteps, funds, this.defaultCurrency));
  }

  private leaveClosing(): void {
    this.budgets.requestReload();
    this.router.navigateByUrl('/dashboard');
  }

  private applyDefaults(defaults: BudgetDefaults): void {
    if (!this.hasBudgets()) this.budgetName.set(defaults.name);
    if (defaults.funds.length > 0) {
      this.funds.set(defaults.funds.map((name) => ({ name })));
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
    if (step === 'allocate') {
      if (this.closing) {
        this.refreshDrafts();
      } else {
        this.plans.set(planAllocations(this.accounts(), this.plans()));
      }
    }
    this.step.set(step);
  }

  protected back(): void {
    this.goTo(this.steps[this.stepNumber() - 2]);
  }

  protected next(): void {
    const problem = this.validate(this.step());
    if (problem) {
      this.error.set(problem);
      return;
    }
    if (this.stepNumber() >= this.steps.length) {
      this.submit();
    } else {
      this.goTo(this.steps[this.stepNumber()]);
    }
  }

  protected addFund(): void {
    this.funds.update((list) => [...list, { name: '' }]);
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
    if (step === 'budget') {
      return this.budgetName().trim() ? '' : translate('wizard.err.budgetName');
    }
    if (step === 'funds') {
      const funds = this.funds();
      if (funds.length === 0) return translate('wizard.err.addFund');
      if (funds.some((f) => !f.name.trim())) return translate('error.fundName');
      if (new Set(funds.map((f) => f.name.trim())).size !== funds.length) {
        return translate('wizard.err.uniqueFunds');
      }
      return '';
    }
    if (step === 'accounts') {
      if (this.closing) return this.keptAccounts().length > 0 ? '' : translate('wizard.err.keepAccount');
      if (this.accounts().some((a) => !a.name.trim())) return translate('wizard.err.accountName');
      if (this.balanceInputs().some((input) => input.nativeElement.validity.badInput)) {
        return translate('account.invalidBalance');
      }
      if (this.accounts().some((a) => a.amount !== null && !hasAtMostTwoDecimals(a.amount))) {
        return translate('wizard.err.accountBalance');
      }
      return '';
    }
    if (this.closing) {
      if (this.successorStep()?.hasBadInput()) return translate('error.lineValue');
      return successorProblem(this.drafts()) || investmentProblem(this.drafts(), this.fundNeeds());
    }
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
    return {
      successorName: this.budgetName().trim(),
      funds: this.successorFunds(),
      initialFundAmounts: successorAmounts(this.drafts()),
      excludedAccountIds: this.activeAccounts()
        .map((account) => account.id)
        .filter((id) => this.excludedIds().has(id)),
    };
  }

  private submit(): void {
    if (this.submitting()) return;
    this.error.set('');
    this.submitting.set(true);
    const closed = this.closedBudget();
    const request = closed
      ? this.budgets.closeBudget(closed.id, this.buildCloseCommand()).pipe(
        /* The successor's layout is a copy made by the server; without it the dashboard still opens. */
        concatMap((id) =>
          this.prefs.load().pipe(
            map(() => id),
            catchError(() => of(id)),
          ),
        ),
      )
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
