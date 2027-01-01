import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Money, PayoutDTO } from './models';

export interface PositionBody {
  accountId: string;
  fundId: string;
  name: string;
  openedOn: string;
  openingValue: Money;
  earlierPayouts: PayoutDTO[];
}

export interface UpdatePositionBody extends PositionBody {
  /** The stored value unchanged keeps its date; null means never updated. */
  lastValue: number | null;
  taxPercent: number | null;
  /** Only for a closed position, and required there. */
  closedOn: string | null;
}

@Injectable({ providedIn: 'root' })
export class PositionService {
  private readonly http = inject(HttpClient);

  createPosition(body: PositionBody): Observable<string> {
    return this.http.post<string>('/api/positions', body);
  }

  updatePosition(id: string, body: UpdatePositionBody): Observable<void> {
    return this.http.put<void>(`/api/positions/${id}`, { id, ...body });
  }

  closePosition(id: string, closedOn: string, value: number): Observable<void> {
    return this.http.post<void>(`/api/positions/${id}/close`, { id, closedOn, value });
  }

  reopenPosition(id: string): Observable<void> {
    return this.http.post<void>(`/api/positions/${id}/reopen`, null);
  }

  deletePosition(id: string): Observable<void> {
    return this.http.delete<void>(`/api/positions/${id}`);
  }
}
