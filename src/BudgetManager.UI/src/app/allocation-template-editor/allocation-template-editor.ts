import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { minimumAmount, stepsProblem, toAllocationSteps } from '../shared/allocation';
import {
  AllocationSteps,
  StepDraft,
  firstFundId,
  newStep,
  stepFunds,
  stepProblemText,
  stepsFrom,
  withRemainder,
} from '../shared/allocation-steps/allocation-steps';
import { httpErrorMessage } from '../shared/http-error';
import { BudgetService } from '../shared/budget';
import { Modal } from '../shared/modal';
import { AllocationTemplateDTO, FundDTO, pickable } from '../shared/models';
import { TemplateExamples } from '../shared/template-examples';

const maxNameLength = 100;

@Component({
  selector: 'app-allocation-template-editor',
  imports: [AllocationSteps, FormsModule, Modal, TranslatePipe],
  templateUrl: './allocation-template-editor.html',
  styleUrl: './allocation-template-editor.scss',
})
export class AllocationTemplateEditor implements OnInit {
  private readonly budgets = inject(BudgetService);
  private readonly examples = inject(TemplateExamples);
  private readonly destroyRef = inject(DestroyRef);

  /** The template to edit; null creates a new one. */
  readonly template = input<AllocationTemplateDTO | null>(null);
  readonly funds = input.required<readonly FundDTO[]>();
  readonly templates = input<readonly AllocationTemplateDTO[]>([]);
  readonly closed = output<void>();
  readonly saved = output<void>();

  protected readonly maxNameLength = maxNameLength;
  protected readonly submitting = signal(false);
  protected readonly error = signal('');

  protected name = '';
  protected readonly steps = signal<StepDraft[]>([]);
  protected readonly example = signal<number | null>(null);

  protected readonly stepChoices = computed(() => stepFunds(this.funds(), this.steps().map((s) => s.fundId)));

  protected readonly sample = computed(
    () => this.example() ?? 2 * (minimumAmount(toAllocationSteps(this.steps())) ?? 0),
  );

  protected title = '';

  ngOnInit(): void {
    const template = this.template();
    this.name = template?.name ?? '';
    this.title = template
      ? translate('templates.editNamed', { name: template.name })
      : translate('templates.newTitle');
    this.example.set(template ? this.examples.get(template.id) : null);
    this.steps.set(template ? stepsFrom(template.steps) : this.stepsOfAllFunds());
  }

  protected clearSteps(): void {
    this.steps.set(withRemainder([], firstFundId(this.funds())));
  }

  private stepsOfAllFunds(): StepDraft[] {
    const funds = pickable(this.funds());
    return withRemainder(
      funds.slice(0, -1).map((fund) => newStep(fund.id)),
      funds.at(-1)?.id,
    );
  }

  protected setExample(value: number | null): void {
    this.example.set(value);
    const id = this.template()?.id;
    if (id) this.examples.set(id, value);
  }

  protected save(): void {
    if (this.submitting()) return;
    const budgetId = this.budgets.currentBudgetId();
    if (!budgetId) return;
    const name = this.name.trim();
    const problem = name ? stepProblemText(stepsProblem(this.steps())) : translate('templates.nameRequired');
    if (problem) {
      this.error.set(problem);
      return;
    }

    if (this.templates().some((t) => t.id !== this.template()?.id && t.name === name)) {
      this.error.set(translate('templates.nameTaken'));
      return;
    }

    const body = { name, steps: toAllocationSteps(this.steps()) };
    const id = this.template()?.id;
    const request: Observable<unknown> = id
      ? this.budgets.updateAllocationTemplate(budgetId, id, body)
      : this.budgets.createAllocationTemplate(budgetId, body);
    this.error.set('');
    this.submitting.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (created) => {
        this.submitting.set(false);
        if (!id) this.examples.set(created as string, this.example());
        this.saved.emit();
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(
          httpErrorMessage(response, {
            invalid: translate('templates.linesInvalid'),
            gone: translate('templates.budgetGone'),
            conflict: translate('templates.nameTaken'),
            fallback: translate('templates.saveFallback'),
          }),
        );
      },
    });
  }
}
