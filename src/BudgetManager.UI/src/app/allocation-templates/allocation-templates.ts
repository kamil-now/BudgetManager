import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { AllocationTemplateEditor } from '../allocation-template-editor/allocation-template-editor';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { firstFundId } from '../shared/allocation-steps/allocation-steps';
import { httpErrorMessage } from '../shared/http-error';
import { LedgerService } from '../shared/ledger';
import { Modal } from '../shared/modal';
import { AllocationTemplateDTO, BudgetDTO } from '../shared/models';
import { formatAmount } from '../shared/money';
import { TemplateExamples } from '../shared/template-examples';

type LoadState = 'loading' | 'ready' | 'error';

@Component({
  selector: 'app-allocation-templates',
  imports: [AllocationTemplateEditor, Modal, TranslatePipe],
  templateUrl: './allocation-templates.html',
  styleUrl: './allocation-templates.scss',
})
export class AllocationTemplates {
  private readonly ledgers = inject(LedgerService);
  private readonly examples = inject(TemplateExamples);

  /** The ledger's budgets; null while the dialog is closed. */
  readonly budgets = input<readonly BudgetDTO[] | null>(null);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly formatAmount = formatAmount;
  protected readonly loadState = signal<LoadState>('loading');
  protected readonly loadError = signal('');
  protected readonly templates = signal<AllocationTemplateDTO[]>([]);
  protected readonly editing = signal<AllocationTemplateDTO | 'new' | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly removing = signal(false);
  protected readonly error = signal('');

  private request?: Subscription;

  constructor() {
    effect(() => {
      const budgets = this.budgets();
      untracked(() => this.reset(budgets));
    });
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
  }

  protected hasFunds(budgets: readonly BudgetDTO[]): boolean {
    return firstFundId(budgets) !== '';
  }

  protected add(budgets: readonly BudgetDTO[]): void {
    if (this.hasFunds(budgets)) this.editing.set('new');
  }

  protected askRemove(id: string): void {
    this.error.set('');
    this.confirmingId.set(id);
  }

  protected remove(template: AllocationTemplateDTO): void {
    const ledgerId = this.ledgers.currentLedgerId();
    if (!ledgerId || this.removing()) return;
    this.removing.set(true);
    this.error.set('');
    this.request = this.ledgers.deleteAllocationTemplate(ledgerId, template.id).subscribe({
      next: () => {
        this.removing.set(false);
        this.confirmingId.set(null);
        this.examples.set(template.id, null);
        this.templates.update((list) => list.filter((t) => t.id !== template.id));
      },
      error: (response: HttpErrorResponse) => {
        this.removing.set(false);
        this.error.set(
          httpErrorMessage(response, {
            invalid: translate('templates.removeInvalid'),
            gone: translate('templates.removeGone'),
            fallback: translate('templates.removeFallback'),
          }),
        );
      },
    });
  }

  protected onSaved(): void {
    this.editing.set(null);
    this.ledgers.requestReload();
    this.load();
  }

  protected load(): void {
    const ledgerId = this.ledgers.currentLedgerId();
    if (!ledgerId) return;
    this.request?.unsubscribe();
    this.loadState.set('loading');
    this.request = this.ledgers.getAllocationTemplates(ledgerId).subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.loadState.set('ready');
      },
      error: (response: HttpErrorResponse) => {
        this.loadState.set('error');
        this.loadError.set(
          httpErrorMessage(response, {
            invalid: translate('templates.loadError'),
            gone: translate('templates.ledgerGone'),
            fallback: translate('templates.loadError'),
          }),
        );
      },
    });
  }

  private reset(budgets: readonly BudgetDTO[] | null): void {
    this.request?.unsubscribe();
    this.removing.set(false);
    this.confirmingId.set(null);
    this.error.set('');
    this.editing.set(null);
    this.templates.set([]);
    if (budgets) this.load();
  }
}
