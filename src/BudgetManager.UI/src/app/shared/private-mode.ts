import { Injectable, inject } from '@angular/core';
import { setAmountsHidden } from './money';
import { UiState } from './ui-state';

@Injectable({ providedIn: 'root' })
export class PrivateMode {
  private readonly _on = inject(UiState).persisted('privateMode', false);
  readonly on = this._on.asReadonly();

  constructor() {
    setAmountsHidden(this._on());
  }

  toggle(): void {
    this._on.update((on) => !on);
    setAmountsHidden(this._on());
  }
}
