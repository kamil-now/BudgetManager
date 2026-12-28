import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { FundService } from '../shared/fund';
import { httpErrorMessage } from '../shared/http-error';
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { Modal } from '../shared/modal';
import { FundDTO } from '../shared/models';

@Component({
  selector: 'app-fund-form',
  imports: [FormsModule, Modal, TranslatePipe],
  templateUrl: './fund-form.html',
})
export class FundForm {
  private readonly funds = inject(FundService);
  private readonly budgets = inject(BudgetService);
  private readonly store = inject(BudgetStore);
  private readonly destroyRef = inject(DestroyRef);

  readonly open = input(false);
  /** The fund to edit; null adds a new one. */
  readonly fund = input<FundDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected name = '';
  protected archived = false;

  protected get staysArchived(): boolean {
    return this.archived && !!this.fund()?.isArchived;
  }

  constructor() {
    effect(() => {
      if (this.open()) untracked(() => this.reset());
    });
  }

  protected setArchived(archived: boolean): void {
    this.archived = archived;
    if (this.staysArchived) this.name = this.fund()!.name;
  }

  protected submit(): void {
    if (this.submitting()) return;
    const editing = this.fund();
    const budgetId = this.budgets.currentBudgetId();
    if (!editing && !budgetId) return this.error.set(translate('error.noBudget'));
    const name = this.staysArchived ? editing!.name : this.name.trim();
    if (!name) return this.error.set(translate('fund.nameRequired'));
    if (!this.archived && this.store.funds().some((f) => f.id !== editing?.id && !f.isArchived && f.name === name)) {
      return this.error.set(translate('fund.conflict'));
    }

    this.error.set('');
    this.submitting.set(true);
    const request: Observable<unknown> = editing
      ? this.funds.updateFund(editing.id, name, this.archived)
      : this.funds.createFund(budgetId!, name);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.submitting.set(false);
        this.budgets.requestReload();
        this.saved.emit();
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(
          httpErrorMessage(response, {
            invalid: translate('error.invalidDetails'),
            gone: translate(editing ? 'fund.gone' : 'error.budgetGone'),
            conflict: translate('fund.conflict'),
            fallback: translate(editing ? 'fund.saveFallback' : 'fund.fallback'),
          }),
        );
      },
    });
  }

  private reset(): void {
    this.error.set('');
    this.submitting.set(false);
    this.name = this.fund()?.name ?? '';
    this.archived = this.fund()?.isArchived ?? false;
  }
}
