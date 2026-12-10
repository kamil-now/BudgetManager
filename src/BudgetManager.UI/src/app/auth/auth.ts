import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, catchError, of, tap } from 'rxjs';

export interface CurrentUser {
  name: string;
  email: string;
  expiresAt: string | null;
}

export interface RegisterPreferences {
  theme: string;
  dateFormat: string;
  defaultCurrency: string;
  favoriteCurrencies: string[];
  language: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly _user = signal<CurrentUser | null>(null);
  readonly user = this._user.asReadonly();

  load(): Observable<CurrentUser | null> {
    return this.http.get<CurrentUser>('/api/users/me').pipe(
      catchError(() => of(null)),
      tap((user) => this._user.set(user)),
    );
  }

  login(email: string, password: string, rememberMe: boolean): Observable<CurrentUser> {
    return this.http
      .post<CurrentUser>('/api/auth/login', { email, password, rememberMe })
      .pipe(tap((user) => this._user.set(user)));
  }

  demo(): Observable<CurrentUser> {
    return this.http.post<CurrentUser>('/api/auth/demo', null).pipe(tap((user) => this._user.set(user)));
  }

  logout(): Observable<void> {
    return this.http.post<void>('/api/auth/logout', null);
  }

  register(
    email: string,
    password: string,
    name: string | null,
    preferences?: RegisterPreferences,
  ): Observable<string> {
    return this.http.post<string>('/api/auth/register', {
      email,
      password,
      name,
      ...(preferences ? { preferences } : {}),
    });
  }

  deleteAccount(password: string): Observable<void> {
    return this.http.delete<void>('/api/users/me', { body: { password } });
  }

  get isAuthenticated(): boolean {
    return this._user() !== null;
  }

  clear(): void {
    this._user.set(null);
  }
}
