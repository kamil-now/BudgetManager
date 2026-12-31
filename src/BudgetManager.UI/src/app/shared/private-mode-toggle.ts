import { Component, inject, output } from '@angular/core';
import { TranslatePipe } from '../i18n/t.pipe';
import { PrivateMode } from './private-mode';

@Component({
  selector: 'app-private-mode-toggle',
  imports: [TranslatePipe],
  templateUrl: './private-mode-toggle.html',
  host: { style: 'display: contents' },
})
export class PrivateModeToggle {
  readonly toggled = output<void>();
  protected readonly privateMode = inject(PrivateMode);

  protected toggle(): void {
    this.privateMode.toggle();
    this.toggled.emit();
  }
}
