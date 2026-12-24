import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CreateFundInput } from './models';

export interface CreateBudgetCommand {
  ledgerId: string;
  name: string;
  funds: CreateFundInput[];
}

export interface UpdateBudgetBody {
  name: string;
  funds: { id?: string | null; name: string; isArchived: boolean }[];
}

@Injectable({ providedIn: 'root' })
export class BudgetService {
  private readonly http = inject(HttpClient);

  createBudget(command: CreateBudgetCommand): Observable<string> {
    return this.http.post<string>('/api/budgets', command);
  }

  updateBudget(budgetId: string, body: UpdateBudgetBody): Observable<void> {
    return this.http.put<void>(`/api/budgets/${budgetId}`, { id: budgetId, ...body });
  }

  deleteBudget(budgetId: string): Observable<void> {
    return this.http.delete<void>(`/api/budgets/${budgetId}`);
  }

  moveBudget(budgetId: string, sequence: number): Observable<void> {
    return this.http.put<void>(`/api/budgets/${budgetId}/move`, { id: budgetId, sequence });
  }

  moveFund(fundId: string, budgetId: string, sequence: number): Observable<void> {
    return this.http.put<void>(`/api/funds/${fundId}/move`, { id: fundId, budgetId, sequence });
  }
}
