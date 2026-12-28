import { effect, untracked } from '@angular/core';
import { BudgetService } from './budget';

export function reloadOnTick(budgets: BudgetService, reload: () => void): void {
  let initial = true;
  effect(() => {
    budgets.reloadTick();
    if (initial) {
      initial = false;
      return;
    }
    untracked(reload);
  });
}
