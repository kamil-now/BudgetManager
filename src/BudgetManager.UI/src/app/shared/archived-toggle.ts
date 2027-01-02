import { Component, computed, inject } from '@angular/core';
import { TranslatePipe } from '../i18n/t.pipe';
import { BudgetStore } from './budget-store';

@Component({
  selector: 'app-archived-toggle',
  imports: [TranslatePipe],
  templateUrl: './archived-toggle.html',
  host: { style: 'display: contents' },
})
export class ArchivedToggle {
  private readonly store = inject(BudgetStore);
  protected readonly showArchived = this.store.showArchived;
  protected readonly count = computed(() => this.store.archivedIds().size);
}
