import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../auth/auth';
import { SessionService } from '../auth/session';
import { DemoService } from '../demo/demo';
import { LANGUAGES, Language, setLanguage, translate } from '../i18n/i18n';
import { TranslatePipe } from '../i18n/t.pipe';
import { RegisterDraft } from '../register/register-draft';
import { PreferencesService } from '../shared/preferences';
import { LoginDraft } from './login-draft';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, TranslatePipe],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly session = inject(SessionService);
  private readonly prefs = inject(PreferencesService);
  private readonly demo = inject(DemoService);

  protected readonly draft = inject(LoginDraft);
  protected readonly languages = LANGUAGES;

  constructor() {
    inject(RegisterDraft).reset();
    if (!this.auth.isAuthenticated) setLanguage(this.draft.language());
  }

  protected readonly showPassword = signal(false);
  protected readonly submitting = signal(false);
  protected readonly starting = signal(false);
  protected readonly busy = computed(() => this.submitting() || this.starting());
  protected readonly error = signal('');

  protected changeLanguage(language: Language): void {
    this.draft.language.set(language);
    setLanguage(language);
  }

  protected togglePassword(): void {
    this.showPassword.update((shown) => !shown);
  }

  protected toggleTheme(): void {
    this.prefs.cycleTheme();
    setLanguage(this.draft.language());
  }

  protected submit(): void {
    if (this.busy()) {
      return;
    }

    this.error.set('');
    this.submitting.set(true);

    this.auth.login(this.draft.email().trim(), this.draft.password(), this.draft.rememberMe()).subscribe({
      next: () => this.enter(),
      error: (response) => {
        this.submitting.set(false);
        this.error.set(
          translate(
            response.status === 401
              ? 'login.wrong'
              : response.status === 429
                ? 'error.tooManyAttempts'
                : 'login.fallback',
          ),
        );
      },
    });
  }

  protected startDemo(): void {
    if (this.busy()) {
      return;
    }

    this.error.set('');
    this.starting.set(true);

    this.demo.start(this.draft.language()).subscribe({
      next: () => this.enter(),
      error: (response) => {
        this.starting.set(false);
        this.error.set(translate(response.status === 429 ? 'login.demoLimit' : 'login.demoFallback'));
      },
    });
  }

  private enter(): void {
    this.draft.reset();
    this.session.enter();
  }
}
