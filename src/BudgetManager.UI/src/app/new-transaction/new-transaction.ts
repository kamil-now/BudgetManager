import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable, Subscription } from 'rxjs';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { AccountService } from '../shared/account';
import { allocationType } from '../shared/allocation';
import { AllocationStepDTO } from '../shared/allocation-models';
import { AllocationSplit, SplitPrefill, SplitResult } from '../shared/allocation-split/allocation-split';
import { calendarDate, isOpeningDate, toIso, today } from '../shared/date';
import { TransactionCopy } from '../shared/feed-models';
import { httpErrorMessage } from '../shared/http-error';
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { Modal } from '../shared/modal';
import { AccountTransactionDTO, PositionDTO, pickable } from '../shared/models';
import { currencyOptions, hasAtMostTwoDecimals } from '../shared/money';
import { PreferencesService } from '../shared/preferences';
import { TransactionKind } from '../shared/ui-actions';

type Kind = TransactionKind;

const isPositiveAmount = (amount: number | null): amount is number =>
  typeof amount === 'number' && Number.isFinite(amount) && amount > 0;

@Component({
  selector: 'app-new-transaction',
  imports: [AllocationSplit, FormsModule, Modal, TranslatePipe],
  templateUrl: './new-transaction.html',
  styleUrl: './new-transaction.scss',
})
export class NewTransaction {
  private readonly accountsApi = inject(AccountService);
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly prefs = inject(PreferencesService);
  protected readonly store = inject(BudgetStore);
  protected readonly pickable = pickable;

  readonly open = input(false);
  readonly initialKind = input<Kind>('expense');
  readonly transaction = input<AccountTransactionDTO | null>(null);
  readonly copyOf = input<TransactionCopy | null>(null);
  readonly startAllocating = input(false);
  /** The investment a new income is a payout of. */
  readonly payoutOf = input<PositionDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  private readonly split = viewChild(AllocationSplit);
  private detailRequest?: Subscription;

  protected readonly kind = signal<Kind>('expense');
  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected readonly amount = signal<number | null>(null);
  protected readonly currency = signal('EUR');

  protected readonly initialBalance = signal(false);
  protected readonly allocLoading = signal(false);
  protected readonly allocError = signal('');
  protected readonly prefill = signal<SplitPrefill | null>(null);

  protected accountId = '';
  protected date = today();
  protected title = '';
  protected fundId = '';
  protected positionId = '';

  protected readonly currencyOptions = computed(() =>
    currencyOptions(this.prefs.favoriteCurrencies(), [this.currency()]),
  );

  protected readonly positions = computed(() => this.store.budget()?.positions ?? []);

  protected get isEdit(): boolean {
    return this.transaction() !== null;
  }

  constructor() {
    effect(() => {
      if (this.open()) {
        const tx = this.transaction();
        const copy = this.copyOf();
        untracked(() => this.reset(tx, tx ? null : copy));
      }
    });
    effect(() => {
      const accounts = this.store.accounts();
      untracked(() => {
        if (this.open() && !this.accountId) this.accountId = pickable(accounts)[0]?.id ?? '';
      });
    });
  }

  protected setCurrency(currency: string): void {
    this.currency.set(currency);
  }

  protected setPosition(positionId: string): void {
    this.positionId = positionId;
    const position = this.positions().find((p) => p.id === positionId);
    if (position) this.currency.set(position.openingValue.currency);
  }

  protected accountName(accountId: string): string {
    return this.store.accounts().find((a) => a.id === accountId)!.name;
  }

  protected submit(): void {
    if (this.submitting()) return;
    const amount = this.amount();
    if (!this.accountId) return this.error.set(translate('error.chooseAccount'));
    if (!isPositiveAmount(amount)) return this.error.set(translate('error.amountPositive'));
    if (!hasAtMostTwoDecimals(amount)) return this.error.set(translate('error.twoDecimals'));
    if (!this.date) return this.error.set(translate('error.chooseDate'));
    if (this.kind() === 'expense' && !this.initialBalance() && !this.fundId) {
      return this.error.set(translate('error.chooseFund'));
    }
    if (this.allocLoading()) return this.error.set(translate('txd.allocationsLoading'));
    if (this.allocError() && this.kind() === 'income') return this.error.set(this.allocError());

    const split = this.buildSteps();
    if (split.error) return this.error.set(split.error);

    this.error.set('');
    this.submitting.set(true);
    this.save(amount, split.steps ?? null).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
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
            gone: translate('error.accountGone'),
            fallback: translate('txd.fallback'),
          }),
        );
      },
    });
  }

  private save(amount: number, allocations: AllocationStepDTO[] | null): Observable<unknown> {
    const isExpense = this.kind() === 'expense';
    const value = { amount: isExpense ? -amount : amount, currency: this.currency() };
    const title = this.title.trim() || null;
    const tx = this.transaction();

    if (tx && this.initialBalance()) {
      return this.accountsApi.updateInitialBalance(tx.accountId, tx.id, { value, title });
    }

    const details = { value, date: toIso(this.date), title };
    if (isExpense) {
      const body = { ...details, fundId: this.fundId };
      return tx
        ? this.accountsApi.updateExpense(this.accountId, tx.id, body)
        : this.accountsApi.createExpense(this.accountId, body);
    }
    const income = { ...details, positionId: this.positionId || null };
    return tx
      ? this.accountsApi.updateIncome(this.accountId, tx.id, { ...income, allocations })
      : this.accountsApi.createIncome(this.accountId, { ...income, allocations: allocations ?? [] });
  }

  private buildSteps(): SplitResult {
    if (this.kind() === 'expense') return {};
    const split = this.split();
    const tx = this.transaction();
    const valueChanged = !!tx && (this.amount() !== tx.value.amount || this.currency() !== tx.value.currency);
    if (this.initialBalance() || !split || (this.isEdit && !split.touched() && !valueChanged)) return {};
    const result = split.build();
    return result.error ? result : { steps: result.steps ?? [] };
  }

  private reset(tx: AccountTransactionDTO | null, copy: TransactionCopy | null): void {
    const source = tx ?? copy;
    const payoutOf = this.payoutOf();
    const accounts = pickable(this.store.accounts());
    this.error.set('');
    this.submitting.set(false);
    this.fundId = source?.fundId ?? '';
    this.kind.set(source ? (source.value.amount < 0 ? 'expense' : 'income') : this.initialKind());
    this.amount.set(source ? Math.abs(source.value.amount) : null);
    this.currency.set(source?.value.currency ?? payoutOf?.openingValue.currency ?? this.prefs.defaultCurrency());
    this.date = tx ? calendarDate(tx.date) : today();
    this.title = source?.title ?? payoutOf?.name ?? '';
    this.accountId = source?.accountId ?? (accounts.find((a) => a.id === payoutOf?.accountId) ?? accounts[0])?.id ?? '';
    this.positionId = payoutOf?.id ?? '';

    this.initialBalance.set(!!tx && isOpeningDate(tx.date));
    this.allocLoading.set(false);
    this.allocError.set('');
    const payoutFund = pickable(this.store.funds()).find((f) => f.id === payoutOf?.fundId);
    if (this.startAllocating()) {
      this.prefill.set({ mode: 'steps', touched: true });
    } else if (payoutFund) {
      const remainder = { fundId: payoutFund.id, sequence: 0, type: allocationType.Remainder, value: null };
      this.prefill.set({ mode: 'steps', steps: [remainder] });
    } else {
      const savedIncome = !!source && source.value.amount > 0;
      this.prefill.set(savedIncome || pickable(this.store.funds()).length === 0 ? { mode: 'none' } : null);
    }
    this.detailRequest?.unsubscribe();
    if (tx && tx.value.amount > 0 && !this.initialBalance()) {
      this.loadAllocations(tx, (steps) => this.applySteps(steps));
    } else if (copy && copy.value.amount > 0) {
      // Loaded also without allocations, for the investment that paid the income.
      this.loadAllocations(copy, (steps) => {
        if (copy.allocated) this.prefill.set({ mode: 'steps', steps });
      });
    }
  }

  private applySteps(steps: readonly AllocationStepDTO[]): void {
    const touched = this.startAllocating();
    if (touched || steps.length > 0) this.prefill.set({ mode: 'steps', steps, touched });
  }

  private loadAllocations(source: { accountId: string; id: string }, apply: (steps: readonly AllocationStepDTO[]) => void): void {
    this.allocLoading.set(true);
    this.detailRequest = this.accountsApi
      .getTransaction(source.accountId, source.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => {
          this.allocLoading.set(false);
          this.positionId = detail.positionId ?? '';
          apply(detail.steps ?? []);
        },
        error: () => {
          this.allocLoading.set(false);
          this.allocError.set(translate('txd.loadAllocationsError'));
        },
      });
  }
}
