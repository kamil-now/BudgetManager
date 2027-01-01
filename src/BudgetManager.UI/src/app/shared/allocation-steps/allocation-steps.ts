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
  viewChildren,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import {
  AllocationKind,
  AllocationStep,
  StepProblem,
  kindOf,
  minimumAmount,
  runPipeline,
  stepsProblem,
  takesBack,
  toAllocationSteps,
} from '../allocation';
import { AllocationStepDTO } from '../allocation-models';
import { FundDTO, pickable } from '../models';
import { formatAmount, formatMoney, formatNumber } from '../money';

export interface StepFund {
  id: string;
  label: string;
}

/** The funds a step can pick: archived ones only while a step uses them. */
export function stepFunds(funds: readonly FundDTO[], picked: readonly string[]): StepFund[] {
  return pickable(funds, picked).map((f) => ({
    id: f.id,
    label: f.isArchived ? translate('common.archivedName', { name: f.name }) : f.name,
  }));
}

export function firstFundId(funds: readonly FundDTO[]): string {
  return pickable(funds)[0]?.id ?? '';
}

export interface StepDraft extends AllocationStep {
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

export function stepsFrom(steps: readonly AllocationStepDTO[]): StepDraft[] {
  return [...steps]
    .sort((a, b) => a.sequence - b.sequence)
    .map((s) => newStep(s.fundId, kindOf(s.type), s.value));
}

/** The steps with the one that takes the rest at the end, which every pipeline needs. */
export function withRemainder(steps: StepDraft[], fallbackFundId = ''): StepDraft[] {
  return steps.at(-1)?.kind === 'Remainder' ? steps : [...steps, newStep(fallbackFundId, 'Remainder')];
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

export function stepsProblemText(
  steps: readonly StepDraft[],
  allowNegative: boolean,
  allowZero: boolean,
  typedFunds: boolean,
): string {
  if (!typedFunds) return stepProblemText(stepsProblem(steps, allowNegative, allowZero));
  if (steps.some((s) => !s.fundId.trim())) return translate('error.fundName');
  /* A typed fund may be created empty, so a missing amount counts as 0. */
  const amounts = steps.map((s) => ({ ...s, value: s.value ?? 0 }));
  return stepProblemText(stepsProblem(amounts, allowNegative, allowZero));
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
  readonly disabled = input(false);
  /** The fund is typed with `funds` as suggestions, and a step's `fundId` holds the typed name. */
  readonly typedFunds = input(false);

  protected readonly id = `steps-${++hostSeq}`;
  /** The step added last in this editor; its fund is the default of the next one. */
  private lastAddedKey: number | null = null;
  protected readonly formatNumber = formatNumber;
  private readonly valueInputs = viewChildren<ElementRef<HTMLInputElement>>('valueInput');

  private readonly allocationSteps = computed(() => toAllocationSteps(this.steps()));
  protected readonly minimum = computed(() => (takesBack(this.steps()) ? 0 : minimumAmount(this.allocationSteps())));
  protected readonly problem = computed(() =>
    stepsProblemText(this.steps(), this.allowNegative(), this.allowZero(), this.typedFunds()),
  );

  /* With typed funds a sample of 0 or less means no money to allocate, elsewhere it means that no sample was entered. */
  private readonly available = computed(() => {
    const sample = this.sample();
    if (sample === null) return null;
    if (this.typedFunds()) return Math.max(0, sample);
    return sample > 0 ? sample : null;
  });

  protected readonly run = computed(() => {
    if (takesBack(this.steps())) return null;
    return runPipeline(this.available() ?? this.minimum() ?? 0, this.allocationSteps());
  });

  protected readonly belowMinimum = computed(() => {
    const available = this.available();
    const minimum = this.minimum();
    return available !== null && minimum !== null && available < minimum;
  });

  /** Whether a value holds text that is not a number, which the steps only see as no value. */
  hasBadInput(): boolean {
    return this.valueInputs().some((input) => input.nativeElement.validity.badInput);
  }

  protected money(amount: number): string {
    const currency = this.currency();
    return currency ? formatMoney(amount, currency) : formatAmount(amount);
  }

  protected add(): void {
    const steps = this.steps();
    const added = steps.find((s) => s.key === this.lastAddedKey);
    const previous = steps.filter((s) => s.kind !== 'Remainder').at(-1);
    const step = newStep(this.typedFunds() ? '' : added?.fundId || previous?.fundId || this.funds()[0]?.id || '');
    this.lastAddedKey = step.key;
    this.steps.update((list) => {
      const last = list.at(-1);
      return last?.kind === 'Remainder' ? [...list.slice(0, -1), step, last] : [...list, step];
    });
    this.focusAfterRender(`#${this.id}-${step.key}-value`);
  }

  protected remove(key: number): void {
    this.steps.update((steps) => steps.filter((s) => s.key !== key));
    this.focusAfterRender(`#${this.id}-add`);
  }

  protected patch(key: number, patch: Partial<AllocationStep>): void {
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
