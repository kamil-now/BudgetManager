import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslationKey, translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { Subscription, catchError, of } from 'rxjs';
import { minimumAmount, stepsProblem, takesBack, toAllocationSteps } from '../allocation';
import { AllocationStepDTO } from '../allocation-models';
import {
  AllocationSteps,
  StepDraft,
  firstFundId,
  stepFunds,
  stepProblemText,
  stepsFrom,
  withRemainder,
} from '../allocation-steps/allocation-steps';
import { BudgetService } from '../budget';
import { AllocationTemplateDTO, FundDTO, archivedIdsOf } from '../models';
import { formatMoney, hasAtMostTwoDecimals } from '../money';

export type SplitMode = 'none' | 'steps';

export interface SplitPrefill {
  mode: SplitMode;
  steps?: readonly AllocationStepDTO[];
  touched?: boolean;
}

export interface SplitResult {
  steps?: AllocationStepDTO[];
  error?: string;
}

interface TemplateOption {
  template: AllocationTemplateDTO;
  label: string;
  usable: boolean;
}

let splitSeq = 0;

const isPositive = (value: number | null): value is number =>
  typeof value === 'number' && Number.isFinite(value) && value > 0;

@Component({
  selector: 'app-allocation-split',
  imports: [AllocationSteps, FormsModule, TranslatePipe],
  templateUrl: './allocation-split.html',
  styleUrl: './allocation-split.scss',
})
export class AllocationSplit {
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly funds = input<readonly FundDTO[]>([]);
  readonly amount = input<number | null>(null);
  readonly currency = input('EUR');
  readonly allowNone = input(false);
  readonly disabled = input(false);
  readonly prefill = input<SplitPrefill | null>(null);
  readonly allowNegative = input(false);

  protected readonly templateSelectId = `split-template-${++splitSeq}`;
  protected readonly modes: readonly { value: SplitMode; label: TranslationKey }[] = [
    { value: 'steps', label: 'split.steps' },
    { value: 'none', label: 'split.none' },
  ];

  private readonly _mode = signal<SplitMode>('none');
  readonly mode = this._mode.asReadonly();
  private readonly _touched = signal(false);
  readonly touched = this._touched.asReadonly();

  protected readonly templateId = signal('');
  protected readonly templateSelectShown = signal(true);
  protected readonly steps = signal<StepDraft[]>([]);
  protected readonly templates = signal<AllocationTemplateDTO[] | null>(null);

  private templateRequest?: Subscription;

  protected readonly amountReady = computed(() => {
    const amount = this.amount();
    return isPositive(amount) && hasAtMostTwoDecimals(amount);
  });

  protected readonly options = computed<TemplateOption[]>(() => {
    const currency = this.currency();
    const amount = this.amountReady() ? Math.round((this.amount() as number) * 100) : null;
    const archivedIds = archivedIdsOf(this.funds());
    return (this.templates() ?? [])
      .filter((t) => t.steps.length > 0)
      .map((template) => {
        const min = formatMoney(template.minimumAmount, currency);
        if (template.steps.some((s) => archivedIds.has(s.fundId))) {
          return { template, label: translate('split.usesArchived', { name: template.name }), usable: false };
        }
        const usable = amount === null || Math.round(template.minimumAmount * 100) <= amount;
        const label = !usable
          ? translate('split.needsAtLeast', { name: template.name, amount: min })
          : template.minimumAmount > 0
            ? translate('split.templateOption', { name: template.name, amount: min })
            : template.name;
        return { template, label, usable };
      });
  });

  protected readonly stepChoices = computed(() =>
    stepFunds(this.funds(), this.steps().map((s) => s.fundId)),
  );

  private readonly takesBack = computed(() => this._mode() === 'steps' && takesBack(this.steps()));

  private readonly stepsError = computed(() => {
    const problem = stepProblemText(stepsProblem(this.steps(), this.allowNegative(), true));
    if (problem || this.takesBack()) return problem;
    const minimum = minimumAmount(toAllocationSteps(this.steps()));
    const amount = this.amount();
    if (this.amountReady() && minimum !== null && Math.round(minimum * 100) > Math.round((amount as number) * 100)) {
      return translate('steps.belowMinimum', { amount: formatMoney(minimum, this.currency()) });
    }
    return '';
  });

  constructor() {
    effect(() => {
      this.funds();
      untracked(() => this.loadTemplates());
    });
    effect(() => {
      const prefill = this.prefill();
      untracked(() => this.apply(prefill));
    });
  }

  build(): SplitResult {
    if (this._mode() === 'none') return {};
    const problem = this.stepsError();
    if (problem) return { error: problem };
    return { steps: toAllocationSteps(this.steps()) };
  }

  protected setMode(mode: SplitMode): void {
    this._mode.set(mode);
    this._touched.set(true);
  }

  protected pickOption(templateId: string): void {
    this._touched.set(true);
    this.templateId.set(templateId);
    const template = this.templates()?.find((t) => t.id === templateId);
    if (template) this.steps.set(stepsFrom(template.steps));
  }

  protected showTemplateSelect(): void {
    this.templateSelectShown.set(true);
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>(`#${this.templateSelectId}`)?.focus(),
      { injector: this.injector },
    );
  }

  protected setSteps(steps: StepDraft[]): void {
    this._touched.set(true);
    this.steps.set(steps);
  }

  private apply(prefill: SplitPrefill | null): void {
    this._touched.set(prefill?.touched ?? false);
    const steps = prefill?.steps ?? [];
    this.templateId.set('');
    this.templateSelectShown.set(steps.length === 0);
    this.steps.set(withRemainder(stepsFrom(steps), firstFundId(this.funds())));
    this._mode.set(prefill?.mode ?? 'steps');
  }

  private loadTemplates(): void {
    this.templateRequest?.unsubscribe();
    const budgetId = this.budgets.currentBudgetId();
    if (!budgetId) {
      this.templates.set([]);
      return;
    }
    this.templates.set(null);
    this.templateRequest = this.budgets
      .getAllocationTemplates(budgetId)
      .pipe(
        catchError(() => of<AllocationTemplateDTO[]>([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((list) => this.templates.set(list));
  }
}
