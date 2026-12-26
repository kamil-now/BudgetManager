import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, ElementRef, afterNextRender, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { LedgerService } from '../../shared/ledger';
import { MAX_IMPORT_BYTES, UserDataService, importErrorMessage } from '../../shared/user-data';

@Component({
  selector: 'app-import-data',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './import-data.html',
  styleUrl: './import-data.scss',
})
export class ImportData {
  private readonly userData = inject(UserDataService);
  private readonly ledgers = inject(LedgerService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly imported = output<void>();

  protected readonly submitting = signal(false);
  protected readonly error = signal(this.userData.importFailedNotice());
  protected readonly done = signal(this.userData.importedNotice());

  constructor() {
    if (this.done() || this.error()) {
      this.userData.importedNotice.set(false);
      this.userData.importFailedNotice.set('');
      // The form is at the bottom of a page that has just been created and starts at its top.
      afterNextRender(() => this.host.nativeElement.scrollIntoView());
    }
  }

  protected changed(): void {
    this.error.set('');
    this.done.set(false);
  }

  protected submit(picker: HTMLInputElement): void {
    if (this.submitting()) return;
    this.changed();
    const file = picker.files?.[0];
    if (!file) return this.error.set(translate('userData.fileRequired'));
    if (file.size > MAX_IMPORT_BYTES) return this.error.set(translate('userData.tooLarge'));

    this.submitting.set(true);
    this.userData
      .import(file)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.done.set(true);
          picker.value = '';
          this.showLedgers();
          this.imported.emit();
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          // The browser refuses to send a chosen file that was edited since, so a file to be fixed has to be chosen again.
          if (response.status === 400 || response.status === 422) picker.value = '';
          this.error.set(importErrorMessage(response));
        },
      });
  }

  private showLedgers(): void {
    if (this.ledgers.currentLedgerId()) {
      this.ledgers.refreshLedgers();
    } else {
      // The import is done, so a failed read of the ledgers must not look like a failed import.
      this.ledgers.ensureLedgerSelected().subscribe({ error: () => undefined });
    }
  }
}
