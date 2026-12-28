import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class FundService {
  private readonly http = inject(HttpClient);

  createFund(budgetId: string, name: string): Observable<string> {
    return this.http.post<string>('/api/funds', { budgetId, name });
  }

  updateFund(fundId: string, name: string, isArchived: boolean): Observable<void> {
    return this.http.put<void>(`/api/funds/${fundId}`, { id: fundId, name, isArchived });
  }

  deleteFund(fundId: string): Observable<void> {
    return this.http.delete<void>(`/api/funds/${fundId}`);
  }

  moveFund(fundId: string, sequence: number): Observable<void> {
    return this.http.put<void>(`/api/funds/${fundId}/move`, { id: fundId, sequence });
  }
}
