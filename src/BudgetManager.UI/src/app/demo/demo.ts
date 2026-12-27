import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { AuthService, CurrentUser } from '../auth/auth';
import { Language } from '../i18n/i18n';

@Injectable({ providedIn: 'root' })
export class DemoService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  start(language: Language): Observable<CurrentUser> {
    return this.http.post<CurrentUser>('/api/demo', { language }).pipe(tap((user) => this.auth.set(user)));
  }
}
