import { AllocationStepDTO } from './allocation-models';

export type AllocationKind = 'Fixed' | 'Percent' | 'Remainder';

/**
 * How the API serializes `AllocationStepType` (no `JsonStringEnumConverter` is configured), so the forms
 * send the numeric value: Fixed = 0, Percent = 1, Remainder = 2.
 */
export const allocationType: Record<AllocationKind, number> = { Fixed: 0, Percent: 1, Remainder: 2 };

export const kindOf = (type: number): AllocationKind =>
  type === allocationType.Percent ? 'Percent' : type === allocationType.Remainder ? 'Remainder' : 'Fixed';

export interface AllocationStep {
  fundId: string;
  kind: AllocationKind;
  value: number | null;
}

/** Percents in hundredths of a percent: 100% is 10 000. */
const WHOLE = 10_000n;
/** The server's `Constants.MaxMoneyAmount` in cents. */
const MAX_CENTS = 999_999_999_999_999_999n;

const cents = (value: number | null | undefined): bigint =>
  BigInt(Number.isFinite(value) ? Math.round((value ?? 0) * 100) : 0);
const hundredths = (percent: number | null | undefined): bigint => cents(percent);
const toAmount = (value: bigint): number => Number(value) / 100;

export function toAllocationSteps(steps: readonly AllocationStep[]): AllocationStepDTO[] {
  return (takesBack(steps) ? steps.filter((r) => r.kind !== 'Remainder') : steps).map((r, i) => ({
    fundId: r.fundId,
    sequence: i,
    type: allocationType[r.kind],
    value: r.value,
  }));
}

export function pipelineOrder(steps: readonly AllocationStepDTO[]): number[] {
  return steps.map((_, i) => i).sort((a, b) => steps[a].sequence - steps[b].sequence);
}

function minimumCents(steps: readonly AllocationStepDTO[]): bigint | null {
  let need = 0n;
  let run = 0n;
  const beforeRun = (): bigint | null =>
    need === 0n || run === 0n ? need : run >= WHOLE ? null : ((need - 1n) * WHOLE) / (WHOLE - run) + 1n;
  for (const i of pipelineOrder(steps).reverse()) {
    const step = steps[i];
    if (step.type === allocationType.Percent) {
      run += hundredths(step.value);
      continue;
    }
    const before = beforeRun();
    if (before === null) return null;
    need = before;
    run = 0n;
    if (step.type === allocationType.Fixed) need += cents(step.value);
  }
  return beforeRun();
}

/**
 * Client mirror of the server's minimum (Domain `AllocationPipeline.Minimum`): an income below it
 * is refused. `null` when the steps cannot be funded at all. Exact in integer cents: 50% then Fixed
 * 100 gives 199.99, 33.33% then Fixed 100 gives 149.98, 50%, 25% then Fixed 100 gives 399.97.
 */
export function minimumAmount(steps: readonly AllocationStepDTO[]): number | null {
  const need = minimumCents(steps);
  return need === null ? null : toAmount(need);
}

export interface PipelineRow {
  index: number;
  fundId: string;
  kind: AllocationKind;
  /** What was left before a fixed or remainder step, or before the first step of a run of percent steps. */
  base: number;
  percent: number | null;
  amount: number;
  left: number;
  short: number;
}

export interface PipelineRun {
  minimum: number | null;
  enough: boolean;
  rows: PipelineRow[];
}

export function runPipeline(income: number, steps: readonly AllocationStepDTO[]): PipelineRun {
  const need = minimumCents(steps);
  let remaining = BigInt(Math.max(0, Math.round((Number.isFinite(income) ? income : 0) * 100)));
  const enough = need !== null && remaining >= need;
  let base = remaining;
  const rows = pipelineOrder(steps).map((i): PipelineRow => {
    const step = steps[i];
    const kind = kindOf(step.type);
    const percent = kind === 'Percent';
    const want = kind === 'Fixed' ? cents(step.value) : percent ? (base * hundredths(step.value)) / WHOLE : remaining;
    const take = want < remaining ? want : remaining;
    const before = remaining;
    remaining -= take;
    const row: PipelineRow = {
      index: i,
      fundId: step.fundId,
      kind,
      base: toAmount(percent ? base : before),
      percent: percent ? (step.value ?? 0) : null,
      amount: toAmount(take),
      left: toAmount(remaining),
      short: toAmount(want - take),
    };
    if (!percent) base = remaining;
    return row;
  });
  return {
    minimum: need === null ? null : toAmount(need),
    enough,
    rows,
  };
}

export type StepProblem =
  | ''
  | 'empty'
  | 'fund'
  | 'value'
  | 'decimals'
  | 'percentRange'
  | 'percentRun'
  | 'tooLarge'
  | 'takesBackWithPercent';

const hasTwoDecimals = (value: number): boolean => Math.abs(value * 100 - Math.round(value * 100)) < 1e-6;

export const takesBack = (steps: readonly AllocationStep[]): boolean =>
  steps.some((r) => r.kind === 'Fixed' && r.value !== null && r.value < 0);

export function stepsProblem(
  steps: readonly AllocationStep[],
  allowNegative = false,
  allowZero = false,
): StepProblem {
  if (steps.length === 0) return 'empty';
  if (steps.some((r) => !r.fundId)) return 'fund';
  for (const r of steps) {
    if (r.kind === 'Remainder') continue;
    if (r.value === null || !Number.isFinite(r.value)) return 'value';
    if (r.kind === 'Fixed' && ((r.value === 0 && !allowZero) || (r.value < 0 && !allowNegative))) return 'value';
    if (r.kind === 'Percent' && (r.value < 0 || (r.value === 0 && !allowZero) || r.value > 100)) {
      return 'percentRange';
    }
    if (!hasTwoDecimals(r.value)) return 'decimals';
  }
  if (takesBack(steps)) {
    return steps.some((r) => r.kind === 'Percent') ? 'takesBackWithPercent' : '';
  }
  let run = 0n;
  for (const r of steps) {
    run = r.kind === 'Percent' ? run + hundredths(r.value) : 0n;
    if (run > WHOLE) return 'percentRun';
  }
  const need = minimumCents(toAllocationSteps(steps));
  return need === null || need > MAX_CENTS ? 'tooLarge' : '';
}
