import { Injectable, inject, signal } from '@angular/core';
import { LoginDraft } from '../login/login-draft';
import { UserPreferences } from '../shared/preferences';
import { browserLocales, suggestPreferences } from '../shared/preferences-suggest';
import { ThemeService } from '../shared/theme';

/**
 * What the registration form holds between its two steps. It lives in the root injector because
 * changing the language on step 2 re-creates the page (the router outlet is keyed on the language),
 * which would otherwise lose everything typed on step 1.
 */
@Injectable({ providedIn: 'root' })
export class RegisterDraft {
  private readonly themes = inject(ThemeService);
  private readonly login = inject(LoginDraft);

  readonly step = signal<1 | 2>(1);
  readonly name = signal('');
  readonly email = signal('');
  readonly password = signal('');
  readonly confirm = signal('');
  readonly error = signal('');
  readonly favoritesTouched = signal(false);
  readonly preferences = signal<UserPreferences>(this.suggest());

  reset(): void {
    this.step.set(1);
    this.name.set('');
    this.email.set('');
    this.password.set('');
    this.confirm.set('');
    this.error.set('');
    this.favoritesTouched.set(false);
    this.preferences.set(this.suggest());
  }

  private suggest(): UserPreferences {
    return { ...suggestPreferences(browserLocales(), this.themes.preference()), language: this.login.language() };
  }
}
