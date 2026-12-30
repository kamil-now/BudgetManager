import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, Subscription, finalize, map, shareReplay } from 'rxjs';
import { FeedFilters, BudgetFeedPageDTO } from './feed-models';
import {
  AllocationTemplateDTO,
  CloseBudgetCommand,
  CreateAllocationTemplateBody,
  CreateBudgetCommand,
  BudgetDefaults,
  BudgetDTO,
  BudgetListItem,
  BudgetStatisticsDTO,
  StatisticsFilters,
  UpdateAllocationTemplateBody,
} from './models';

@Injectable({ providedIn: 'root' })
export class BudgetService {
  private readonly http = inject(HttpClient);
  private readonly storageKey = 'budget-manager.budgetId';

  private readonly _currentBudgetId = signal<string | null>(this.load());
  readonly currentBudgetId = this._currentBudgetId.asReadonly();

  readonly currentBudgetName = signal<string | null>(null);

  private readonly _reloadTick = signal(0);
  readonly reloadTick = this._reloadTick.asReadonly();

  private readonly _budgetList = signal<BudgetListItem[] | null>(null);
  readonly budgetList = this._budgetList.asReadonly();
  private listRequest?: Subscription;

  requestReload(): void {
    this._reloadTick.update((n) => n + 1);
  }

  refreshBudgets(): void {
    this.listRequest?.unsubscribe();
    this.listRequest = this.listBudgets().subscribe({
      next: (list) => {
        this._budgetList.set(list);
        if (this._currentBudgetId() === null && list.length > 0) this.setCurrentBudgetId(list[0].id);
      },
      error: () => undefined,
    });
  }

  setCurrentBudgetId(id: string): void {
    this._currentBudgetId.set(id);
    try {
      localStorage.setItem(this.storageKey, id);
    } catch {
      // storage unavailable; the id stays in memory only
    }
  }

  clearCurrentBudget(): void {
    this._currentBudgetId.set(null);
    this.currentBudgetName.set(null);
    this.listRequest?.unsubscribe();
    this._budgetList.set(null);
    try {
      localStorage.removeItem(this.storageKey);
    } catch {
      // nothing to clear
    }
  }

  private readonly budgetRequests = new Map<string, Observable<BudgetDTO>>();

  listBudgets(): Observable<BudgetListItem[]> {
    return this.http.get<BudgetListItem[]>('/api/budgets');
  }

  getDefaults(): Observable<BudgetDefaults> {
    return this.http.get<BudgetDefaults>('/api/budgets/defaults');
  }

  ensureBudgetSelected(): Observable<string | null> {
    const current = this._currentBudgetId();
    return this.listBudgets().pipe(
      map((budgets) => {
        if (budgets.length === 0) {
          this.clearCurrentBudget();
          this._budgetList.set(budgets);
          return null;
        }
        this._budgetList.set(budgets);
        const chosen = budgets.find((budget) => budget.id === current) ?? budgets[0];
        this.setCurrentBudgetId(chosen.id);
        this.currentBudgetName.set(chosen.name);
        return chosen.id;
      }),
    );
  }

  getBudget(id: string): Observable<BudgetDTO> {
    const inFlight = this.budgetRequests.get(id);
    if (inFlight) return inFlight;
    const request = this.http.get<BudgetDTO>(`/api/budgets/${id}`).pipe(
      finalize(() => this.budgetRequests.delete(id)),
      shareReplay({ bufferSize: 1, refCount: true }),
    );
    this.budgetRequests.set(id, request);
    return request;
  }

  getFeed(
    id: string,
    filters: FeedFilters,
    offset: number,
    limit: number,
  ): Observable<BudgetFeedPageDTO> {
    const { types, ...rest } = filters;
    let params = toParams({ ...rest, offset, limit });
    for (const type of types ?? []) params = params.append('types', type);
    return this.http.get<BudgetFeedPageDTO>(`/api/budgets/${id}/feed`, { params });
  }

  getStatistics(id: string, filters?: StatisticsFilters): Observable<BudgetStatisticsDTO> {
    return this.http.get<BudgetStatisticsDTO>(`/api/budgets/${id}/statistics`, {
      params: toParams(filters),
    });
  }

  createBudget(command: CreateBudgetCommand): Observable<string> {
    return this.http.post<string>('/api/budgets', command);
  }

  closeBudget(id: string, command: CloseBudgetCommand): Observable<string> {
    return this.http.post<string>(`/api/budgets/${id}/close`, { budgetId: id, ...command });
  }

  updateBudget(id: string, name: string): Observable<void> {
    return this.http.put<void>(`/api/budgets/${id}`, { id, name });
  }

  deleteBudget(id: string): Observable<void> {
    return this.http.delete<void>(`/api/budgets/${id}`);
  }

  getAllocationTemplates(budgetId: string): Observable<AllocationTemplateDTO[]> {
    return this.http.get<AllocationTemplateDTO[]>(`/api/budgets/${budgetId}/allocationTemplates`);
  }

  createAllocationTemplate(budgetId: string, body: CreateAllocationTemplateBody): Observable<string> {
    return this.http.post<string>(`/api/budgets/${budgetId}/allocationTemplates`, { budgetId, ...body });
  }

  updateAllocationTemplate(
    budgetId: string,
    templateId: string,
    body: UpdateAllocationTemplateBody,
  ): Observable<void> {
    return this.http.put<void>(`/api/budgets/${budgetId}/allocationTemplates/${templateId}`, {
      budgetId,
      id: templateId,
      ...body,
    });
  }

  deleteAllocationTemplate(budgetId: string, templateId: string): Observable<void> {
    return this.http.delete<void>(`/api/budgets/${budgetId}/allocationTemplates/${templateId}`);
  }

  private load(): string | null {
    try {
      return localStorage.getItem(this.storageKey);
    } catch {
      return null;
    }
  }
}

function toParams(filters?: object): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(filters ?? {})) {
    if (value !== undefined && value !== null && value !== '') {
      params = params.set(key, String(value));
    }
  }
  return params;
}
