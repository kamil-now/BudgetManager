import { Injectable, signal } from '@angular/core';
import { Language } from '../i18n/i18n';
import { browserLocales, languageOf } from '../shared/preferences-suggest';

/* Lives in the root injector so that a language change, which re-creates the page, keeps what was typed. */
@Injectable({ providedIn: 'root' })
export class LoginDraft {
  readonly language = signal<Language>(languageOf(browserLocales()));
  readonly email = signal('');
  readonly password = signal('');
  readonly rememberMe = signal(false);

  reset(): void {
    this.language.set(languageOf(browserLocales()));
    this.email.set('');
    this.password.set('');
    this.rememberMe.set(false);
  }
}
