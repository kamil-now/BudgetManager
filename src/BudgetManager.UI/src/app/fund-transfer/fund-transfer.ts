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
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { allocationType } from '../shared/allocation';
import { AllocationApi } from '../shared/allocation-api';
import { UpdateAllocationBody } from '../shared/allocation-models';
import { calendarDate, toIso, today } from '../shared/date';
import { httpErrorMessage } from '../shared/http-error';
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { Modal } from '../shared/modal';
import { pickable } from '../shared/models';
import { currencyOptions, formatMoney, hasAtMostTwoDecimals } from '../shared/money';
import { PreferencesService } from '../shared/preferences';
import { DialogOf } from '../shared/ui-actions';

@Component({
  selector: 'app-fund-transfer',
  imports: [FormsModule, Modal, TranslatePipe],
  templateUrl: './fund-transfer.html',
  styleUrl: '../transfer/transfer.scss',
})
export class FundTransfer {
  private readonly api = inject(AllocationApi);
  private readonly budgets = inject(BudgetService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly prefs = inject(PreferencesService);
  private readonly store = inject(BudgetStore);

  readonly dialog = input<DialogOf<'fundTransfer'> | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected readonly fromId = signal('');
  protected readonly toId = signal('');
  protected readonly amount = signal<number | null>(null);
  protected readonly currency = signal('EUR');
  protected readonly currencyOptions = computed(() =>
    currencyOptions(this.prefs.favoriteCurrencies(), [this.currency()]),
  );

  protected date = today();
  protected title = '';

  protected readonly activeFunds = computed(() => pickable(this.store.funds()));

  protected readonly isEdit = computed(() => !!this.dialog()?.transfer);

  protected readonly summary = computed(() => {
    const amount = this.amount();
    const name = (id: string) => this.store.funds().find((f) => f.id === id)?.name ?? '…';
    return {
      amount: formatMoney(amount !== null && amount > 0 ? amount : 0, this.currency()),
      from: name(this.fromId()),
      to: name(this.toId()),
    };
  });

  constructor() {
    effect(() => {
      const dialog = this.dialog();
      if (!dialog) return;
      untracked(() => this.reset(dialog));
    });
  }

  protected submit(): void {
    if (this.submitting()) return;
    const budgetId = this.budgets.currentBudgetId();
    const from = this.fromId();
    const to = this.toId();
    const amount = this.amount();
    if (!budgetId) return this.error.set(translate('allocate.chooseBudget'));
    if (!from || !to) return this.error.set(translate('fundTransfer.chooseBoth'));
    if (from === to) return this.error.set(translate('fundTransfer.different'));
    if (amount === null || !Number.isFinite(amount) || amount <= 0) {
      return this.error.set(translate('error.amountPositive'));
    }
    if (!hasAtMostTwoDecimals(amount)) return this.error.set(translate('error.twoDecimals'));
    if (!this.date) return this.error.set(translate('error.chooseDate'));

    const body: UpdateAllocationBody = {
      currency: this.currency(),
      amount: 0,
      steps: [
        { fundId: from, sequence: 0, type: allocationType.Fixed, value: -amount },
        { fundId: to, sequence: 1, type: allocationType.Fixed, value: amount },
      ],
      date: toIso(this.date),
      title: this.title.trim() || null,
    };
    const edited = this.dialog()?.transfer;
    const request: Observable<unknown> = edited
      ? this.api.updateAllocation(budgetId, edited.id, body)
      : this.api.createAllocation(budgetId, body);

    this.error.set('');
    this.submitting.set(true);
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
            gone: translate('error.fundGone'),
            fallback: translate('transfer.fallback'),
          }),
        );
      },
    });
  }

  private reset(dialog: DialogOf<'fundTransfer'>): void {
    const source = dialog.transfer ?? dialog.copy;
    const [first, second] = this.activeFunds();
    this.error.set('');
    this.submitting.set(false);
    this.fromId.set(source?.fromFundId ?? first?.id ?? '');
    this.toId.set(source?.toFundId ?? second?.id ?? '');
    this.amount.set(source?.value.amount ?? null);
    this.currency.set(source?.value.currency ?? this.prefs.defaultCurrency());
    this.date = dialog.transfer ? calendarDate(dialog.transfer.date) : today();
    this.title = source?.title ?? '';
  }
}
