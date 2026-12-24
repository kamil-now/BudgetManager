import {
  Component,
  DestroyRef,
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
  newStep,
  stepFunds,
  stepProblemText,
  stepsFrom,
  withRemainder,
} from '../allocation-steps/allocation-steps';
import { LedgerService } from '../ledger';
import { AllocationTemplateDTO, BudgetDTO, archivedIdsOf } from '../models';
import { formatMoney, hasAtMostTwoDecimals } from '../money';

export type SplitMode = 'none' | 'steps';

export interface SplitPrefill {
  mode: SplitMode | 'auto';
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
  private readonly ledgers = inject(LedgerService);
  private readonly destroyRef = inject(DestroyRef);

  readonly budgets = input<readonly BudgetDTO[]>([]);
  readonly amount = input<number | null>(null);
  readonly currency = input('EUR');
  readonly allowNone = input(false);
  readonly heading = input('');
  readonly disabled = input(false);
  readonly prefill = input<SplitPrefill | null>(null);
  readonly allowNegative = input(false);

  protected readonly headingId = `split-title-${++splitSeq}`;

  private readonly _mode = signal<SplitMode>('none');
  readonly mode = this._mode.asReadonly();
  private readonly _touched = signal(false);
  readonly touched = this._touched.asReadonly();

  protected readonly templateId = signal('');
  protected readonly steps = signal<StepDraft[]>([]);
  protected readonly templates = signal<AllocationTemplateDTO[] | null>(null);

  private pending: SplitPrefill | null = null;
  /** Prefilled or edited steps, which a template picked automatically does not replace. */
  private keepSteps = false;
  private templateRequest?: Subscription;

  protected readonly modes = computed(() => {
    const all: { value: SplitMode; label: TranslationKey }[] = [
      { value: 'none', label: 'split.none' },
      { value: 'steps', label: 'split.steps' },
    ];
    return all.filter((m) => m.value !== 'none' || this.allowNone());
  });

  protected readonly amountReady = computed(() => {
    const amount = this.amount();
    return isPositive(amount) && hasAtMostTwoDecimals(amount);
  });

  protected readonly options = computed<TemplateOption[]>(() => {
    const currency = this.currency();
    const amount = this.amountReady() ? Math.round((this.amount() as number) * 100) : null;
    const archivedIds = archivedIdsOf(this.budgets().flatMap((b) => b.funds));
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

  protected readonly selectedTemplate = computed(
    () => this.options().find((o) => o.template.id === this.templateId())?.template,
  );

  protected readonly funds = computed(() =>
    stepFunds(this.budgets(), this.steps().map((s) => s.fundId)),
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
      this.budgets();
      untracked(() => this.loadTemplates());
    });
    effect(() => {
      const prefill = this.prefill();
      untracked(() => this.apply(prefill));
    });
    effect(() => {
      this.options();
      untracked(() => this.pickTemplate());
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
    if (mode === 'steps') this.pickTemplate();
    this.touch();
  }

  protected pickOption(templateId: string): void {
    this.touch();
    this.templateId.set(templateId);
    const template = this.selectedTemplate();
    if (template) this.steps.set(stepsFrom(template.steps));
  }

  protected setSteps(steps: StepDraft[]): void {
    this.touch();
    this.keepSteps = true;
    this.steps.set(steps);
  }

  private touch(): void {
    this._touched.set(true);
    this.pending = null;
  }

  private firstStep(): StepDraft {
    return newStep(firstFundId(this.budgets()), 'Remainder');
  }

  private apply(prefill: SplitPrefill | null): void {
    this._touched.set(prefill?.touched ?? false);
    const steps = prefill?.steps ?? [];
    this.keepSteps = steps.length > 0;
    this.steps.set(this.keepSteps ? withRemainder(stepsFrom(steps), firstFundId(this.budgets())) : []);
    const mode = prefill?.mode ?? (this.allowNone() ? 'none' : 'auto');
    this._mode.set(mode === 'auto' ? 'steps' : mode);
    this.pending = mode === 'auto' && this.templates() === null ? { ...prefill, mode } : null;
    if (!this.pending) this.pickTemplate();
  }

  private pickTemplate(): void {
    if (this._mode() !== 'steps') return;
    const options = this.options();
    if (!options.some((o) => o.template.id === this.templateId())) {
      this.templateId.set(options.find((o) => o.usable)?.template.id ?? '');
      const template = this.selectedTemplate();
      if (template && !this.keepSteps) {
        this.steps.set(stepsFrom(template.steps));
      }
    }
    if (this.steps().length === 0) this.steps.set([this.firstStep()]);
  }

  private loadTemplates(): void {
    this.templateRequest?.unsubscribe();
    const ledgerId = this.ledgers.currentLedgerId();
    if (!ledgerId) {
      this.templates.set([]);
      this.afterTemplates();
      return;
    }
    this.templates.set(null);
    this.templateRequest = this.ledgers
      .getAllocationTemplates(ledgerId)
      .pipe(
        catchError(() => of<AllocationTemplateDTO[]>([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((list) => {
        this.templates.set(list);
        this.afterTemplates();
      });
  }

  private afterTemplates(): void {
    if (this.pending) this.apply(this.pending);
    else this.pickTemplate();
  }
}
