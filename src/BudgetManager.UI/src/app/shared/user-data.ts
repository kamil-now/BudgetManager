import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { translate } from '../i18n/i18n';
import { httpErrorMessage } from './http-error';

export const USER_DATA_EXPORT_URL = '/api/users/me/export';

/** Matches UsersController.MaxImportBytes in the API. */
export const MAX_IMPORT_BYTES = 10 * 1024 * 1024;

@Injectable({ providedIn: 'root' })
export class UserDataService {
  private readonly http = inject(HttpClient);

  /** Outlives the import form, which is re-created when the imported settings change the language. */
  readonly importedNotice = signal(false);

  readonly importFailedNotice = signal('');

  /** Sends the file unread: parsing it here would round amounts beyond the precision of a JavaScript number. */
  import(file: File): Observable<void> {
    return this.http.post<void>('/api/users/me/import', file, {
      headers: { 'Content-Type': 'application/json' },
    });
  }
}

export function importErrorMessage(response: HttpErrorResponse): string {
  // The server may have finished an import whose response got lost.
  if (response.status === 0) return translate('userData.importUnknown');
  const malformed = translate('userData.malformed');
  return httpErrorMessage(response, {
    invalid: malformed,
    malformed,
    fallback: translate('userData.importError'),
  });
}
