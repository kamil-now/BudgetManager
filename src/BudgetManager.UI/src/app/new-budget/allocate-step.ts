import { Component, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '../i18n/t.pipe';
import { formatMoney } from '../shared/money';
import { AllocationPlan, PlanFund, leftover } from './initial-allocation';

@Component({
  selector: 'app-allocate-step',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './allocate-step.html',
  styleUrl: './allocate-step.scss',
})
export class AllocateStep {
  readonly funds = input.required<readonly PlanFund[]>();
  readonly plans = input.required<readonly AllocationPlan[]>();
  readonly changed = output<AllocationPlan[]>();

  protected readonly formatMoney = formatMoney;

  protected left(plan: AllocationPlan): number {
    return leftover(plan.total, plan.amounts);
  }

  protected allocated(plan: AllocationPlan): number {
    return (Math.round(plan.total * 100) - Math.round(this.left(plan) * 100)) / 100;
  }

  protected inputId(plan: AllocationPlan, fund: number): string {
    return `ia-${plan.currency}-${fund}`;
  }

  protected setAmount(plan: AllocationPlan, fund: number, value: number | null): void {
    plan.amounts[fund] = value;
    this.emit();
  }

  protected addRest(plan: AllocationPlan, fund: number): void {
    const current = Math.round((plan.amounts[fund] ?? 0) * 100);
    const left = Math.round(this.left(plan) * 100);
    plan.amounts[fund] = Math.max(0, current + left) / 100;
    this.emit();
  }

  private emit(): void {
    this.changed.emit([...this.plans()]);
  }
}
