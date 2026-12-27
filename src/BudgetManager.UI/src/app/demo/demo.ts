import { HttpClient } from '@angular/common/http';
import { Injectable, effect, inject, signal } from '@angular/core';
import { Observable, catchError, forkJoin, map, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../auth/auth';
import { Language } from '../i18n/i18n';
import { LedgerService } from '../shared/ledger';
import { PreferencesService } from '../shared/preferences';
import { UiState } from '../shared/ui-state';

interface Demo {
  expiresAt: string;
  currentUserId: string;
  users: { userId: string; title: string; description: string }[];
}

@Injectable({ providedIn: 'root' })
export class DemoService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly ledgers = inject(LedgerService);
  private readonly prefs = inject(PreferencesService);
  private readonly uiState = inject(UiState);

  private readonly _demo = signal<Demo | null>(null);
  readonly demo = this._demo.asReadonly();

  constructor() {
    effect(() => {
      if (this.auth.user() === null) this._demo.set(null);
    });
  }

  load(): Observable<Demo | null> {
    return this.http.get<Demo | null>('/api/demo').pipe(
      catchError(() => of(null)),
      tap((demo) => this._demo.set(demo)),
    );
  }

  start(language: Language): Observable<void> {
    return this.http.post('/api/demo', { language }).pipe(switchMap(() => this.openFresh()));
  }

  switchTo(userId: string): Observable<void> {
    return this.http.post('/api/demo/switch', { userId }).pipe(switchMap(() => this.openFresh()));
  }

  /* A page load gives every root service fresh state, so nothing of the previous profile stays in memory. */
  private openFresh(): Observable<void> {
    this.ledgers.clearCurrentLedger();
    this.uiState.clear();
    return forkJoin([
      this.prefs.load().pipe(catchError(() => of(null))),
      this.ledgers.ensureLedgerSelected().pipe(catchError(() => of(undefined))),
    ]).pipe(
      map(([, id]) => {
        /* Back restores this page from the back/forward cache with the start or switch still running. */
        addEventListener('pageshow', (event) => event.persisted && location.reload());
        location.assign(id === null ? '/new-ledger' : '/dashboard');
      }),
    );
  }
}
