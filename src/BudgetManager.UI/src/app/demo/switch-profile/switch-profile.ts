import { Component, inject, output, signal } from '@angular/core';
import { translate } from '../../i18n/i18n';
import { TranslatePipe } from '../../i18n/t.pipe';
import { Modal } from '../../shared/modal';
import { DemoService } from '../demo';

@Component({
  selector: 'app-switch-profile',
  imports: [Modal, TranslatePipe],
  templateUrl: './switch-profile.html',
  styleUrl: './switch-profile.scss',
})
export class SwitchProfile {
  private readonly service = inject(DemoService);

  readonly closed = output<void>();

  protected readonly demo = this.service.demo;
  protected readonly switching = signal(false);
  protected readonly error = signal('');

  protected pick(userId: string): void {
    if (this.switching()) return;
    this.error.set('');
    this.switching.set(true);
    this.service.switchTo(userId).subscribe({
      error: () => {
        this.switching.set(false);
        this.error.set(translate('demo.switchError'));
      },
    });
  }
}
