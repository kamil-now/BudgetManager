import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AllocationDTO, CreateAllocationBody, UpdateAllocationBody } from './allocation-models';

@Injectable({ providedIn: 'root' })
export class AllocationApi {
  private readonly http = inject(HttpClient);

  getAllocation(budgetId: string, id: string): Observable<AllocationDTO> {
    return this.http.get<AllocationDTO>(`/api/budgets/${budgetId}/allocations/${id}`);
  }

  createAllocation(budgetId: string, body: CreateAllocationBody): Observable<string> {
    return this.http.post<string>(`/api/budgets/${budgetId}/allocations`, {
      budgetId,
      ...body,
    });
  }

  updateAllocation(budgetId: string, id: string, body: UpdateAllocationBody): Observable<void> {
    return this.http.put<void>(`/api/budgets/${budgetId}/allocations/${id}`, {
      budgetId,
      id,
      ...body,
    });
  }

  deleteAllocation(budgetId: string, id: string): Observable<void> {
    return this.http.delete<void>(`/api/budgets/${budgetId}/allocations/${id}`);
  }
}
