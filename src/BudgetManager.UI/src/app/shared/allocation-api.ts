import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AllocationDTO, CreateAllocationBody, UpdateAllocationBody } from './allocation-models';

@Injectable({ providedIn: 'root' })
export class AllocationApi {
  private readonly http = inject(HttpClient);

  getAllocation(ledgerId: string, id: string): Observable<AllocationDTO> {
    return this.http.get<AllocationDTO>(`/api/ledgers/${ledgerId}/allocations/${id}`);
  }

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
