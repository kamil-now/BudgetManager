import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  model,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import {
  AllocationKind,
  AllocationRule,
  StepProblem,
  kindOf,
  minimumAmount,
  runPipeline,
  stepsProblem,
  takesBack,
  toAllocationLines,
} from '../allocation';
import { FundAmount } from '../allocation-models';
import { BudgetDTO, pickable } from '../models';
import { formatAmount, formatMoney, formatNumber } from '../money';

export interface StepFund {
  id: string;
  label: string;
  group?: string;
}

/** The funds a step can pick, grouped by budget: archived ones only while a step uses them, unless all are listed. */
export function stepFunds(
  budgets: readonly BudgetDTO[],
  picked: readonly string[],
  withArchived = false,
): StepFund[] {
  return budgets.flatMap((b) =>
    (withArchived ? b.funds : pickable(b.funds, picked)).map((f) => ({
      id: f.id,
      label: f.isArchived ? translate('common.archivedName', { name: f.name }) : f.name,
      group: b.name,
    })),
  );
}

export function firstFundId(budgets: readonly BudgetDTO[]): string {
  return pickable(budgets.flatMap((b) => b.funds))[0]?.id ?? '';
}

export interface StepDraft extends AllocationRule {
  key: number;
}

let draftSeq = 0;
let hostSeq = 0;

export function newStep(
  fundId = '',
  kind: AllocationKind = 'Fixed',
  value: number | null = null,
): StepDraft {
  return { key: ++draftSeq, fundId, kind, value };
}

export function stepsFromLines(
  lines: readonly {
    fundId: string;
    sequence: number;
    type: number;
    amount?: number | null;
    percent?: number | null;
  }[],
): StepDraft[] {
  return [...lines]
    .sort((a, b) => a.sequence - b.sequence)
    .map((l) => {
      const kind = kindOf(l.type);
      return newStep(l.fundId, kind, (kind === 'Percent' ? l.percent : kind === 'Fixed' ? l.amount : null) ?? null);
    });
}

/** The steps with the one that takes the rest at the end, which every pipeline needs. */
export function withRemainder(steps: StepDraft[], fallbackFundId = ''): StepDraft[] {
  return steps.at(-1)?.kind === 'Remainder' ? steps : [...steps, newStep(fallbackFundId, 'Remainder')];
}

export function stepsFromAmounts(lines: readonly FundAmount[], fallbackFundId: string): StepDraft[] {
  return withRemainder(
    lines.map((a) => newStep(a.fundId, 'Fixed', a.amount)),
    fallbackFundId,
  );
}

export function stepProblemText(problem: StepProblem): string {
  switch (problem) {
    case 'empty':
      return translate('templates.atLeastOne');
    case 'fund':
      return translate('split.fundEveryLine');
    case 'value':
      return translate('error.lineValue');
    case 'decimals':
      return translate('error.twoDecimalPlaces');
    case 'percentRange':
      return translate('steps.percentRange');
    case 'percentRun':
      return translate('steps.percentRun');
    case 'tooLarge':
      return translate('steps.tooLarge');
    case 'takesBackWithPercent':
      return translate('steps.takesBackWithPercent');
    default:
      return '';
  }
}

@Component({
  selector: 'app-allocation-steps',
  imports: [CdkDrag, CdkDragHandle, CdkDropList, FormsModule, TranslatePipe],
  templateUrl: './allocation-steps.html',
  styleUrl: './allocation-steps.scss',
})
export class AllocationSteps {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly funds = input<readonly StepFund[]>([]);
  readonly currency = input('');
  readonly steps = model<StepDraft[]>([]);
  readonly sample = input<number | null>(null);
  readonly allowNegative = input(false);
  readonly allowZero = input(false);

  protected readonly id = `steps-${++hostSeq}`;
  /** The step added last in this editor; its fund is the default of the next one. */
  private lastAddedKey: number | null = null;
  protected readonly formatNumber = formatNumber;

  protected readonly groups = computed(() => {
    const groups: { label: string | null; funds: StepFund[] }[] = [];
    for (const fund of this.funds()) {
      const label = fund.group ?? null;
      let group = groups.find((g) => g.label === label);
      if (!group) groups.push((group = { label, funds: [] }));
      group.funds.push(fund);
    }
    return groups;
  });

  private readonly lines = computed(() => toAllocationLines(this.steps()));
  protected readonly minimum = computed(() => (takesBack(this.steps()) ? 0 : minimumAmount(this.lines())));
  protected readonly problem = computed(() =>
    stepProblemText(stepsProblem(this.steps(), this.allowNegative(), this.allowZero())),
  );

  protected readonly run = computed(() => {
    if (takesBack(this.steps())) return null;
    const sample = this.sample();
    return runPipeline(sample !== null && sample > 0 ? sample : (this.minimum() ?? 0), this.lines());
  });

  protected readonly belowMinimum = computed(() => {
    const sample = this.sample();
    const minimum = this.minimum();
    return sample !== null && sample > 0 && minimum !== null && sample < minimum;
  });

  protected money(amount: number): string {
    const currency = this.currency();
    return currency ? formatMoney(amount, currency) : formatAmount(amount);
  }

  protected add(): void {
    const steps = this.steps();
    const added = steps.find((s) => s.key === this.lastAddedKey);
    const previous = steps.filter((s) => s.kind !== 'Remainder').at(-1);
    const step = newStep(added?.fundId || previous?.fundId || this.funds()[0]?.id || '');
    this.lastAddedKey = step.key;
    this.steps.update((list) => {
      const last = list.at(-1);
      return last?.kind === 'Remainder' ? [...list.slice(0, -1), step, last] : [...list, step];
    });
    this.focusAfterRender(`#${this.id}-${step.key}-fund`);
  }

  protected remove(key: number): void {
    this.steps.update((steps) => steps.filter((s) => s.key !== key));
    this.focusAfterRender(`#${this.id}-add`);
  }

  protected patch(key: number, patch: Partial<AllocationRule>): void {
    this.steps.update((steps) => steps.map((s) => (s.key === key ? { ...s, ...patch } : s)));
  }

  protected setKind(step: StepDraft, kind: AllocationKind): void {
    if (step.kind !== kind) this.patch(step.key, { kind, value: null });
  }

  /* Remainder stays last. */
  protected readonly stepSlot = (index: number): boolean =>
    index < this.steps().filter((s) => s.kind !== 'Remainder').length;

  protected dropStep(event: CdkDragDrop<unknown>): void {
    if (event.previousIndex === event.currentIndex) return;
    const steps = [...this.steps()];
    moveItemInArray(steps, event.previousIndex, event.currentIndex);
    this.steps.set(steps);
  }

  private focusAfterRender(selector: string): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(),
      { injector: this.injector },
    );
  }
}
