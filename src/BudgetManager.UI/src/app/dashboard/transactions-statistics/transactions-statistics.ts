import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, of, switchMap } from 'rxjs';
import { TranslationKey } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { BudgetService } from '../../shared/budget';
import { FeedFilters } from '../../shared/feed-models';
import { Balance, BudgetStatisticsDTO } from '../../shared/models';
import { amountClass, signedMoney, sortCurrencies } from '../../shared/money';
import { reloadOnTick } from '../../shared/reload';

const amounts = (balance: Balance) =>
  sortCurrencies(Object.keys(balance)).map((currency) => ({
    currency,
    text: signedMoney(balance[currency], currency),
    cls: amountClass(balance[currency]),
  }));

@Component({
  selector: 'app-transactions-statistics',
  imports: [TranslatePipe],
  templateUrl: './transactions-statistics.html',
  styleUrl: './transactions-statistics.scss',
})
export class TransactionsStatistics {
  private readonly budgets = inject(BudgetService);

  readonly budgetId = input.required<string>();
  readonly filters = input.required<FeedFilters>();

  private readonly attempt = signal(0);
  private readonly statistics = signal<BudgetStatisticsDTO | null>(null);
  protected readonly loading = signal(true);
  protected readonly failed = computed(() => !this.loading() && !this.statistics());
  private shownBudgetId: string | null = null;

  private readonly request = computed(() => {
    // read only to send the same request again
    this.attempt();
    return { budgetId: this.budgetId(), filters: this.filters() };
  });

  protected readonly figures = computed(() => {
    const statistics = this.statistics();
    if (!statistics) return [];
    const figure = (label: TranslationKey, balance: Balance) => ({ label, amounts: amounts(balance) });
    return [
      figure('stats.net', statistics.net),
      figure('stats.allocated', statistics.allocated),
      figure('stats.spent', statistics.spent),
    ];
  });

  constructor() {
    reloadOnTick(this.budgets, () => this.retry());
    toObservable(this.request)
      .pipe(
        switchMap(({ budgetId, filters }) => {
          if (budgetId !== this.shownBudgetId) this.statistics.set(null);
          this.shownBudgetId = budgetId;
          this.loading.set(true);
          return this.budgets.getStatistics(budgetId, filters).pipe(catchError(() => of(null)));
        }),
        takeUntilDestroyed(),
      )
      .subscribe((statistics) => {
        this.statistics.set(statistics);
        this.loading.set(false);
      });
  }

  protected retry(): void {
    this.attempt.update((n) => n + 1);
  }
}
