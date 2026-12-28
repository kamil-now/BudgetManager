import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, forkJoin, of } from 'rxjs';
import { BudgetService } from '../shared/budget';
import { PreferencesService } from '../shared/preferences';
import { AuthService } from './auth';

@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly auth = inject(AuthService);
  private readonly budgets = inject(BudgetService);
  private readonly router = inject(Router);
  private readonly prefs = inject(PreferencesService);

  enter(): void {
    forkJoin([
      this.prefs.load().pipe(catchError(() => of(null))),
      this.budgets.ensureBudgetSelected().pipe(catchError(() => of(undefined))),
    ]).subscribe(([, id]) => this.router.navigateByUrl(id === null ? '/new-budget' : '/dashboard'));
  }

  /* Leaves only after the server has ended the session: a page load would abort the request and keep the session alive. */
  signOut(): void {
    const leave = () => {
      this.auth.clear();
      this.budgets.clearCurrentBudget();
      this.router.navigateByUrl('/');
    };
    this.auth.logout().subscribe({ complete: leave, error: leave });
  }
}
