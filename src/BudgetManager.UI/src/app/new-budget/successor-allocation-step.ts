import { Component, computed, input, output, viewChildren } from '@angular/core';
import { TranslatePipe } from '../i18n/t.pipe';
import { AllocationSteps, StepDraft } from '../shared/allocation-steps/allocation-steps';
import { FundDTO } from '../shared/models';
import { formatMoney } from '../shared/money';
import { SuccessorDraft } from './successor-allocation';

@Component({
  selector: 'app-successor-allocation-step',
  imports: [AllocationSteps, TranslatePipe],
  templateUrl: './successor-allocation-step.html',
  styleUrl: './successor-allocation-step.scss',
})
export class SuccessorAllocationStep {
  readonly drafts = input.required<readonly SuccessorDraft[]>();
  readonly funds = input.required<readonly FundDTO[]>();
  readonly lostTemplates = input.required<readonly string[]>();
  readonly changed = output<SuccessorDraft[]>();

  private readonly editors = viewChildren(AllocationSteps);
  protected readonly formatMoney = formatMoney;

  protected readonly suggestions = computed(() => this.funds().map(({ name }) => ({ id: name, label: name })));

  hasBadInput(): boolean {
    return this.editors().some((editor) => editor.hasBadInput());
  }

  protected setSteps(currency: string, steps: StepDraft[]): void {
    this.changed.emit(this.drafts().map((d) => (d.currency === currency ? { ...d, steps } : d)));
  }
}
