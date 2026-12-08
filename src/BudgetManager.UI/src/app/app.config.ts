import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth/auth';
import { authInterceptor } from './auth/auth.interceptor';
import { routes } from './app.routes';
import { PreferencesService } from './shared/preferences';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    provideAppInitializer(() => {
      const preferences = inject(PreferencesService);
      return firstValueFrom(inject(AuthService).load()).then(() => preferences.refresh());
    }),
  ],
};
