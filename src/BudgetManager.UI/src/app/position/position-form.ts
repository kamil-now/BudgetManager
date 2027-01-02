import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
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
import { BudgetService } from '../shared/budget';
import { BudgetStore } from '../shared/budget-store';
import { calendarDate, formatDate, toIso, today } from '../shared/date';
import { httpErrorMessage } from '../shared/http-error';
import { Modal } from '../shared/modal';
import { pickable } from '../shared/models';
import { balanceLines, currencyOptions, formatAmount, hasAtMostTwoDecimals } from '../shared/money';
import { PositionBody, PositionService } from '../shared/position';
import { PreferencesService } from '../shared/preferences';
import { DialogOf } from '../shared/ui-actions';

/** Matches Constants.MaxEarlierPayouts in the API. */
const MAX_EARLIER_PAYOUTS = 1000;

interface PayoutRow {
  date: string;
  amount: number | null;
}

@Component({
  selector: 'app-position-form',
  imports: [FormsModule, Modal, TranslatePipe],
  templateUrl: './position-form.html',
  styleUrl: './position-form.scss',
})
export class PositionForm {
  private readonly positions = inject(PositionService);
  private readonly budgets = inject(BudgetService);
  private readonly prefs = inject(PreferencesService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly store = inject(BudgetStore);
  protected readonly pickable = pickable;
  protected readonly formatAmount = formatAmount;
  protected readonly maxEarlierPayouts = MAX_EARLIER_PAYOUTS;

  readonly dialog = input<DialogOf<'positionForm'> | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly accountId = signal('');
  protected readonly currency = signal('EUR');
  protected readonly payouts = signal<PayoutRow[]>([]);

  protected name = '';
  protected fundId = '';
  protected openedOn = today();
  protected openingValue: number | null = null;
  protected lastValue: number | null = null;
  protected closedOn = '';
  protected taxPercent: number | null = null;

  /** The currencies to choose from; none when the account holds no money yet, so any currency goes. */
  protected readonly accountCurrencies = computed(() => {
    const position = this.dialog()?.position;
    // A position with payouts keeps its currency.
    if (position && position.payouts.length + position.earlierPayouts.length > 0) {
      return [position.openingValue.currency];
    }
    const held = balanceLines(this.store.accounts().find((a) => a.id === this.accountId())?.balance).map((l) => l.currency);
    return position ? [...new Set([position.openingValue.currency, ...held])] : held;
  });

  protected readonly allCurrencies = computed(() =>
    currencyOptions(this.prefs.favoriteCurrencies(), [this.currency()]),
  );

  constructor() {
    effect(() => {
      if (this.dialog()) untracked(() => this.reset());
    });
  }

  protected setAccount(accountId: string): void {
    this.accountId.set(accountId);
    const choices = this.accountCurrencies();
    if (choices.length > 0 && !choices.includes(this.currency())) {
      const preferred = this.prefs.defaultCurrency();
      this.currency.set(choices.includes(preferred) ? preferred : choices[0]);
    }
  }

  protected addPayout(): void {
    this.payouts.update((rows) => [...rows, { date: today(), amount: null }]);
  }

  protected removePayout(row: PayoutRow): void {
    this.payouts.update((rows) => rows.filter((r) => r !== row));
  }

  protected submit(): void {
    if (this.submitting()) return;
    const problem = this.problem();
    if (problem) return this.error.set(problem);

    const position = this.dialog()!.position;
    const body: PositionBody = {
      accountId: this.accountId(),
      fundId: this.fundId,
      name: this.name.trim(),
      openedOn: toIso(this.openedOn),
      openingValue: { amount: this.openingValue!, currency: this.currency() },
      earlierPayouts: this.payouts().map((p) => ({ date: toIso(p.date), amount: p.amount! })),
    };
    const request: Observable<unknown> = position
      ? this.positions.updatePosition(position.id, {
        ...body,
        lastValue: this.lastValue,
        taxPercent: this.taxPercent,
        lastValueDate: this.lastValueDate(),
      })
      : this.positions.createPosition(body);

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
            gone: translate(position ? 'position.gone' : 'error.fundGone'),
            fallback: translate('position.fallback'),
          }),
        );
      },
    });
  }

  /** Of the edited position: the closing date, or the day of the value, which stays the stored one while the value is unchanged. */
  private lastValueDate(): string | null {
    const position = this.dialog()!.position!;
    if (position.isClosed) return toIso(this.closedOn);
    if (this.lastValue === null) return null;
    return toIso(this.lastValue === position.lastValue ? calendarDate(position.lastValueDate!) : today());
  }

  private problem(): string {
    const position = this.dialog()!.position;
    const inputs = [...this.host.nativeElement.querySelectorAll('input')];
    // Text that is not a number reads as empty, which would clear an optional value.
    if (inputs.some((i) => i.validity.badInput)) return translate('error.invalidDetails');
    if (!this.name.trim()) return translate('position.nameRequired');
    if (!this.fundId) return translate('error.chooseFund');
    if (!this.accountId()) return translate('error.chooseAccount');
    if (!this.openedOn || (position?.isClosed && !this.closedOn)) return translate('error.chooseDate');
    if (this.openingValue === null || this.openingValue <= 0) return translate('error.amountPositive');
    if (position?.isClosed && this.lastValue === null) return translate('error.amountNotNegative');
    if (this.lastValue !== null && this.lastValue < 0) return translate('error.amountNotNegative');
    if (this.taxPercent !== null && (this.taxPercent < 0 || this.taxPercent > 100)) return translate('position.taxRange');
    if (this.payouts().some((p) => !p.date || p.amount === null || p.amount <= 0)) {
      return translate('position.payoutIncomplete');
    }
    if (position && !position.isClosed && this.lastValue !== null) {
      const updated = this.lastValueDate()!;
      if (updated < toIso(this.openedOn)) return translate('position.openedAfterUpdate', { date: formatDate(updated) });
    }
    const numbers = [this.openingValue, this.lastValue, this.taxPercent, ...this.payouts().map((p) => p.amount)];
    return numbers.every(hasAtMostTwoDecimals) ? '' : translate('error.twoDecimalPlaces');
  }

  private reset(): void {
    const { position, accountId } = this.dialog()!;
    this.error.set('');
    this.submitting.set(false);
    this.name = position?.name ?? '';
    this.fundId = position?.fundId ?? '';
    this.openedOn = position ? calendarDate(position.openedOn) : today();
    this.openingValue = position?.openingValue.amount ?? null;
    this.lastValue = position?.lastValue ?? null;
    this.closedOn = position?.isClosed ? calendarDate(position.lastValueDate!) : '';
    this.taxPercent = position?.taxPercent ?? null;
    this.payouts.set(
      position?.earlierPayouts.map((p) => ({ date: calendarDate(p.date), amount: p.amount })) ?? [],
    );
    this.currency.set(position?.openingValue.currency ?? this.prefs.defaultCurrency());
    this.setAccount(position?.accountId ?? accountId ?? pickable(this.store.accounts())[0]?.id ?? '');
  }
}
