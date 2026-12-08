import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { LedgerService } from '../shared/ledger';
import { AuthService } from './auth';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const ledgers = inject(LedgerService);
  const router = inject(Router);
  return next(req).pipe(
    catchError((error: unknown) => {
      /*
       * The session expired or was ended elsewhere: sign out and go to the login page.
       * Login and register answer 401 for bad credentials, which the forms handle themselves.
       */
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        auth.isAuthenticated &&
        !req.url.includes('/api/auth/')
      ) {
        auth.clear();
        ledgers.clearCurrentLedger();
        router.navigateByUrl('/');
      }
      return throwError(() => error);
    }),
  );
};
