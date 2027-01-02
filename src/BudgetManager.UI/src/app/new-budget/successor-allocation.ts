import { translate } from '../i18n/i18n';
import { minimumAmount, runPipeline, toAllocationSteps } from '../shared/allocation';
import { InitialFundAmount } from '../shared/allocation-models';
import {
  StepDraft,
  newStep,
  stepsProblemText,
  withRemainder,
} from '../shared/allocation-steps/allocation-steps';
import { AllocationTemplateDTO, CloseBudgetCommand, FundDTO, PositionDTO } from '../shared/models';
import { formatMoney, sumBalances } from '../shared/money';
import { PlanAccount, accountTotals } from './initial-allocation';

/** The `fundId` of a step holds the typed fund name. */
export interface SuccessorDraft {
  currency: string;
  total: number;
  steps: StepDraft[];
}

type SuccessorFund = CloseBudgetCommand['funds'][number];

/** What the open investments of a fund need it to get in one currency. */
export interface FundNeed {
  name: string;
  currency: string;
  amount: number;
}

/*
  A currency that has no money to allocate any more keeps its steps, without amounts, only while they name a fund that no section before it names, so that no typed name is lost.
  The new budget needs a fund, so there is one list of steps even without money to allocate.
*/
export function draftSteps(
  accounts: readonly PlanAccount[],
  previous: readonly SuccessorDraft[],
  fundedSteps: ReadonlyMap<string, StepDraft[]>,
  funds: readonly string[],
  defaultCurrency: string,
): SuccessorDraft[] {
  const totals = accountTotals(accounts);
  /* A currency added later follows the typed names, so that renamed or removed funds do not come back. */
  const names = previous.length > 0 ? fundNames(previous).filter((name) => name) : funds;
  const prefilled = (): StepDraft[] =>
    withRemainder(
      names.slice(0, -1).map((name) => newStep(name)),
      names.at(-1),
    );
  const drafts: SuccessorDraft[] = totals
    .filter((t) => t.total > 0)
    .map(({ currency, total }) => ({
      currency,
      total,
      steps: fundedSteps.get(currency) ?? previous.find((p) => p.currency === currency)?.steps ?? prefilled(),
    }));
  const emptied = previous.filter((p) => !drafts.some((d) => d.currency === p.currency));
  for (const draft of emptied) {
    const named = fundNames(drafts);
    if (fundNames([draft]).every((name) => !name || named.includes(name))) continue;
    drafts.push({
      currency: draft.currency,
      total: totals.find((t) => t.currency === draft.currency)?.total ?? 0,
      steps: draft.steps.map((step) => (step.kind === 'Fixed' ? { ...step, value: null } : step)),
    });
  }
  if (drafts.length > 0) return drafts;
  const { currency, total } = totals[0] ?? { currency: defaultCurrency, total: 0 };
  return [{ currency, total, steps: prefilled() }];
}

export function fundNames(drafts: readonly SuccessorDraft[]): string[] {
  const names = drafts.flatMap((draft) => draft.steps.map((step) => step.fundId.trim()));
  return [...new Set(names)];
}

export function successorFunds(names: readonly string[], activeFunds: readonly FundDTO[]): SuccessorFund[] {
  return names.map((name) => ({
    name,
    continuedFundId: activeFunds.find((fund) => fund.name.trim() === name)?.id ?? null,
  }));
}

export function successorAmounts(drafts: readonly SuccessorDraft[]): InitialFundAmount[] {
  return drafts.flatMap(({ currency, total, steps }) => {
    const sums = new Map<string, number>();
    for (const row of runPipeline(total, toAllocationSteps(steps)).rows) {
      const name = row.fundId.trim();
      sums.set(name, (sums.get(name) ?? 0) + Math.round(row.amount * 100));
    }
    return [...sums]
      .filter(([, sum]) => sum > 0)
      .map(([fundName, sum]) => ({ fundName, value: { amount: sum / 100, currency } }));
  });
}

export function fundNeeds(openPositions: readonly PositionDTO[], funds: readonly FundDTO[]): FundNeed[] {
  return funds.flatMap((fund) => {
    const openingValues = openPositions
      .filter((position) => position.fundId === fund.id)
      .map(({ openingValue }) => ({ [openingValue.currency]: openingValue.amount }));
    return Object.entries(sumBalances(openingValues)).map(([currency, amount]) => ({
      name: fund.name.trim(),
      currency,
      amount,
    }));
  });
}

/** A fund that is not named any more gets nothing, so this also refuses to drop it. */
export function investmentProblem(drafts: readonly SuccessorDraft[], needs: readonly FundNeed[]): string {
  const amounts = successorAmounts(drafts);
  const unmet = needs.find(({ name, currency, amount }) => {
    const given = amounts.find((a) => a.fundName === name && a.value.currency === currency);
    return (given?.value.amount ?? 0) < amount;
  });
  return unmet
    ? translate('wizard.err.investments', {
        fund: unmet.name,
        amount: formatMoney(unmet.amount, unmet.currency),
      })
    : '';
}

/** Mirrors the server's `Budget.Close`. */
export function lostTemplates(
  templates: readonly AllocationTemplateDTO[],
  funds: readonly SuccessorFund[],
): string[] {
  const continued = new Set(funds.map((fund) => fund.continuedFundId));
  return templates
    .filter((template) => template.steps.some((step) => !continued.has(step.fundId)))
    .map((template) => template.name);
}

export function successorProblem(drafts: readonly SuccessorDraft[]): string {
  for (const { currency, total, steps } of drafts) {
    const problem = stepsProblemText(steps, false, true, true);
    if (problem) return problem;
    const minimum = minimumAmount(toAllocationSteps(steps));
    if (minimum !== null && minimum > Math.max(0, total)) {
      return translate('steps.belowMinimum', { amount: formatMoney(minimum, currency) });
    }
  }
  return '';
}
