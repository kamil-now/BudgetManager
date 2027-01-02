import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, map } from 'rxjs';
import { dateRange, feedRow, toTransaction } from '../dashboard/dashboard-data';
import { gainAmount, gainPercent, positionValue } from '../dashboard/investments-panel/investments';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { calendarDate, formatDate } from '../shared/date';
import { FeedItemDTO } from '../shared/feed-models';
import { httpErrorMessage } from '../shared/http-error';
import { Modal } from '../shared/modal';
import { LinkedPayoutDTO } from '../shared/models';
import { formatAmount, formatMoney, signedMoney, signedPercent } from '../shared/money';
import { PositionService } from '../shared/position';
import { UiActions } from '../shared/ui-actions';

/** The most the feed returns at once, far more than the incomes of one account on one day. */
const DAY_LIMIT = 200;

@Component({
  selector: 'app-position-details',
  imports: [Modal, TranslatePipe],
  templateUrl: './position-details.html',
  styleUrl: './position-details.scss',
})
export class PositionDetails {
  private readonly budgets = inject(BudgetService);
  private readonly positions = inject(PositionService);
  private readonly ui = inject(UiActions);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly store = inject(BudgetStore);

  /** The position shown; null keeps the dialog closed. */
  readonly id = input<string | null>(null);
  readonly closed = output<void>();

  protected readonly formatAmount = formatAmount;
  protected readonly formatDate = formatDate;
  protected readonly formatMoney = formatMoney;
  protected readonly signedMoney = signedMoney;
  protected readonly signedPercent = signedPercent;
  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  /* Until the budget is read again, the position shown is the one from before the last save. */
  protected readonly busy = computed(() => this.submitting() || this.store.loading());

  protected readonly view = computed(() => {
    const budget = this.store.budget();
    const position = budget?.positions.find((p) => p.id === this.id());
    if (!budget || !position) return null;
    const account = budget.accounts.find((a) => a.id === position.accountId)!;
    const fund = budget.funds.find((f) => f.id === position.fundId)!;
    const payouts = [
      ...position.payouts.map((p) => ({
        date: p.date,
        amount: p.amount,
        linked: p,
        account: budget.accounts.find((a) => a.id === p.accountId)!,
      })),
      ...position.earlierPayouts.map((p) => ({ date: p.date, amount: p.amount, linked: null, account: null })),
    ].sort((a, b) => a.date.localeCompare(b.date));
    return {
      position,
      account,
      fund,
      payouts,
      value: positionValue(position),
      gain: gainAmount(position),
      percent: gainPercent([position]),
      /* The server refuses to change a position of an archived account or fund. */
      locked: account.isArchived || fund.isArchived,
    };
  });

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.submitting.set(false);
        this.error.set('');
      });
    });
  }

  protected submit(): void {
    const position = this.view()!.position;
    if (this.submitting()) return;
    if (!position.isClosed) return this.ui.open({ kind: 'closePosition', position });

    this.run(this.positions.reopenPosition(position.id), 'position.fallback', () => this.budgets.requestReload());
  }

  protected edit(): void {
    this.ui.open({ kind: 'positionForm', position: this.view()!.position });
  }

  protected remove(): void {
    this.ui.open({ kind: 'deletePosition', position: this.view()!.position });
  }

  protected addPayout(): void {
    this.ui.open({ kind: 'transaction', initialKind: 'income', payoutOf: this.view()!.position });
  }

  protected editPayout(payout: LinkedPayoutDTO): void {
    this.withItem(payout, (item) =>
      this.ui.open({ kind: 'transaction', initialKind: 'income', transaction: toTransaction(item) }),
    );
  }

  protected deletePayout(payout: LinkedPayoutDTO): void {
    this.withItem(payout, (item) => this.ui.open({ kind: 'confirmDelete', item }));
  }

  /* The dialogs of the transaction list take its item, so a payout is looked up there. */
  private withItem(payout: LinkedPayoutDTO, then: (item: FeedItemDTO) => void): void {
    if (this.submitting()) return;
    const day = calendarDate(payout.date);
    const filters = { ...dateRange(day, day), accountId: payout.accountId, types: ['Income' as const] };
    const item = this.budgets
      .getFeed(this.budgets.currentBudgetId()!, filters, 0, DAY_LIMIT)
      .pipe(map((page) => page.items.find((i) => i.id === payout.id)));

    this.run(item, 'position.payoutFallback', (found) => {
      if (!found) return this.error.set(translate('delete.gone'));
      if (feedRow(found, this.store.archivedIds()).locked) return this.error.set(translate('tx.locked'));
      then(found);
    });
  }

  private run<T>(request: Observable<T>, fallback: 'position.fallback' | 'position.payoutFallback', done: (result: T) => void): void {
    this.error.set('');
    this.submitting.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (result) => {
        this.submitting.set(false);
        done(result);
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(
          httpErrorMessage(response, {
            invalid: translate('error.invalidDetails'),
            gone: translate('position.gone'),
            fallback: translate(fallback),
          }),
        );
      },
    });
  }
}
