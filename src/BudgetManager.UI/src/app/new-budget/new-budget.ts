import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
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
import { Observable } from 'rxjs';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { BudgetService, CreateBudgetCommand } from '../shared/budget';
import { httpErrorMessage } from '../shared/http-error';
import { LedgerService } from '../shared/ledger';
import { LedgerStore } from '../shared/ledger-store';
import { Modal } from '../shared/modal';
import { BudgetDTO, FundDTO } from '../shared/models';
import { UiState } from '../shared/ui-state';

const maxNameLength = 100;

interface FundForm {
  /** Stable id so ngModel control names survive a fund being removed from the middle. */
  id: number;
  name: string;
  /** The saved fund this row edits; none for a fund added in the form. */
  fundId?: string;
  archived: boolean;
  /** Archived when the form opened. */
  wasArchived: boolean;
  isUsed: boolean;
}

let fundSeq = 0;

const newFund = (): FundForm => ({ id: ++fundSeq, name: '', archived: false, wasArchived: false, isUsed: false });

const staysArchived = (fund: FundForm): boolean => fund.archived && fund.wasArchived;

const existingFund = (fund: FundDTO): FundForm => ({
  id: ++fundSeq,
  name: fund.name,
  fundId: fund.id,
  archived: fund.isArchived,
  wasArchived: fund.isArchived,
  isUsed: fund.isUsed,
});

@Component({
  selector: 'app-new-budget',
  imports: [CdkDrag, CdkDragHandle, CdkDropList, FormsModule, Modal, TranslatePipe],
  templateUrl: './new-budget.html',
  styleUrl: './new-budget.scss',
})
export class NewBudget {
  private readonly budgets = inject(BudgetService);
  private readonly ledgers = inject(LedgerService);
  private readonly store = inject(LedgerStore);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);

  readonly open = input(false);
  /** The budget to edit; null creates a new one. */
  readonly budget = input<BudgetDTO | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  private readonly fundsList = viewChild<ElementRef<HTMLElement>>('fundsList');

  protected readonly maxNameLength = maxNameLength;
  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected name = '';
  protected readonly funds = signal<FundForm[]>([newFund()]);
  /** Saved funds that a template step uses; the server refuses to remove them. */
  private readonly usedFundIds = signal<ReadonlySet<string>>(new Set());
  protected readonly showArchived = inject(UiState).persisted('budgets.showArchived', false);
  /** Funds archived before the form opened are hidden unless shown; they are sent either way. */
  protected readonly archivedCount = computed(() => this.funds().filter(staysArchived).length);
  protected readonly active = computed(() => this.funds().filter((f) => !f.archived));
  protected readonly shownFunds = computed(() =>
    this.showArchived() ? this.funds() : this.funds().filter((f) => !staysArchived(f)),
  );
  protected readonly staysArchived = staysArchived;

  constructor() {
    effect(() => {
      if (this.open()) untracked(() => this.reset());
    });
  }

  protected addFund(): void {
    const editing = this.budget() !== null;
    this.funds.update((list) => (editing ? [newFund(), ...list] : [...list, newFund()]));
    afterNextRender(() => this.focusFund(editing ? 0 : this.funds().length - 1), { injector: this.injector });
  }

  /** Active funds come first in both `funds` and `shownFunds`, so a slot among them is the same index in each. */
  protected readonly fundSlot = (index: number): boolean => index < this.active().length;

  protected dropFund(event: CdkDragDrop<unknown>): void {
    if (event.previousIndex === event.currentIndex) return;
    const funds = [...this.funds()];
    moveItemInArray(funds, event.previousIndex, event.currentIndex);
    this.funds.set(funds);
  }

  protected setArchived(fund: FundForm, archived: boolean): void {
    fund.archived = archived;
    if (staysArchived(fund)) fund.name = this.budget()!.funds.find((f) => f.id === fund.fundId)!.name;
    const rest = this.funds().filter((f) => f !== fund);
    this.funds.set(archived ? [...rest, fund] : [fund, ...rest]);
  }

  protected isUsed(fund: FundForm): boolean {
    return fund.isUsed || (!!fund.fundId && this.usedFundIds().has(fund.fundId));
  }

  protected removeFund(fund: FundForm): void {
    this.funds.update((list) => list.filter((f) => f.id !== fund.id));
  }

  protected submit(): void {
    if (this.submitting()) return;
    const problem = this.validate();
    if (problem) return this.error.set(problem);

    this.error.set('');
    this.submitting.set(true);
    const editing = this.budget();
    const request: Observable<unknown> = editing
      ? this.budgets.updateBudget(editing.id, {
        name: this.name.trim(),
        funds: this.funds().map((f) => ({
          id: f.fundId ?? null,
          name: staysArchived(f) ? f.name : f.name.trim(),
          isArchived: f.archived,
        })),
      })
      : this.budgets.createBudget(this.buildCommand());
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.submitting.set(false);
        this.ledgers.requestReload();
        this.saved.emit();
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(
          httpErrorMessage(response, {
            invalid: translate('error.invalidDetails'),
            gone: translate(editing ? 'budget.gone' : 'error.ledgerGone'),
            conflict: translate('budget.conflict'),
            fallback: translate(editing ? 'budget.saveFallback' : 'budget.fallback'),
          }),
        );
      },
    });
  }

  private validate(): string {
    const names = this.funds().map((f) => f.name.trim());
    const open = this.funds()
      .filter((f) => !f.archived)
      .map((f) => f.name.trim());
    if (!this.budget() && !this.ledgers.currentLedgerId()) return translate('error.noLedger');
    if (!this.name.trim()) return translate('budget.nameRequired');
    if (this.store.budgets().some((b) => b.id !== this.budget()?.id && b.name === this.name.trim())) {
      return translate('budget.conflict');
    }
    if (names.some((n) => !n)) return translate('error.fundName');
    if (new Set(open).size !== open.length) return translate('wizard.err.uniqueFunds');
    return '';
  }

  private buildCommand(): CreateBudgetCommand {
    return {
      ledgerId: this.ledgers.currentLedgerId()!,
      name: this.name.trim(),
      funds: this.funds().map((f) => ({ name: f.name.trim() })),
    };
  }

  private reset(): void {
    this.error.set('');
    this.submitting.set(false);
    const budget = this.budget();
    this.name = budget?.name ?? '';
    this.funds.set(budget?.funds.length ? budget.funds.map(existingFund) : [newFund()]);
    this.usedFundIds.set(new Set());
    const ledgerId = this.ledgers.currentLedgerId();
    if (!budget || !ledgerId) return;
    this.ledgers
      .getAllocationTemplates(ledgerId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (templates) =>
          this.usedFundIds.set(new Set(templates.flatMap((t) => t.steps.map((s) => s.fundId)))),
        error: () => undefined,
      });
  }

  private focusFund(index: number): void {
    this.fundsList()?.nativeElement.querySelectorAll<HTMLElement>('.f-name input')[index]?.focus();
  }
}
