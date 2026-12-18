import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CreateAllocationBody, UpdateAllocationBody } from './allocation-models';

@Injectable({ providedIn: 'root' })
export class AllocationApi {
  private readonly http = inject(HttpClient);

  createAllocation(ledgerId: string, body: CreateAllocationBody): Observable<string> {
    return this.http.post<string>(`/api/ledgers/${ledgerId}/allocations`, {
      ledgerId,
      ...body,
    });
  }

  updateAllocation(ledgerId: string, id: string, body: UpdateAllocationBody): Observable<void> {
    return this.http.put<void>(`/api/ledgers/${ledgerId}/allocations/${id}`, {
      ledgerId,
      id,
      ...body,
    });
  }

  deleteAllocation(ledgerId: string, id: string): Observable<void> {
    return this.http.delete<void>(`/api/ledgers/${ledgerId}/allocations/${id}`);
  }
}
