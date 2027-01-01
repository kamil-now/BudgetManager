import { Component } from '@angular/core';
import { TranslatePipe } from '../i18n/t.pipe';

/** Marks an investments account. */
@Component({
  selector: 'app-investment-icon',
  imports: [TranslatePipe],
  template: `@let label = 'account.investment' | t;
    <svg class="icon icon-sm" viewBox="0 0 24 24" role="img" [attr.aria-label]="label">
      <title>{{ label }}</title>
      <path d="M3 17l6-6 4 4 8-8M15 7h6v6" />
    </svg>`,
  styles: `
    :host {
      display: flex;
      flex: none;
      color: var(--accent);
    }
  `,
})
export class InvestmentIcon {}
