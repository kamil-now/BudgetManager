import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { CDK_DRAG_CONFIG, DragDropConfig } from '@angular/cdk/drag-drop';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth/auth';
import { authInterceptor } from './auth/auth.interceptor';
import { routes } from './app.routes';
import { DemoService } from './demo/demo';
import { PreferencesService } from './shared/preferences';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    /* A touch drag starts after a long press, so a swipe over a list still scrolls. */
    { provide: CDK_DRAG_CONFIG, useValue: { dragStartDelay: { touch: 300, mouse: 0 } } satisfies DragDropConfig },
    provideHttpClient(withInterceptors([authInterceptor])),
    provideAppInitializer(() => {
      const preferences = inject(PreferencesService);
      const auth = inject(AuthService);
      const demo = inject(DemoService);
      return firstValueFrom(auth.load()).then(() => {
        preferences.refresh();
        return auth.isAuthenticated ? firstValueFrom(demo.load()) : undefined;
      });
    }),
  ],
};
