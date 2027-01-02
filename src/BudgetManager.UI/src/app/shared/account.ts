import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AllocationStepDTO } from './allocation-models';
import { AccountTransactionDTO, Money } from './models';

export interface ExpenseBody {
  value: Money;
  date: string;
  title?: string | null;
  fundId: string;
}

export interface IncomeBody {
  value: Money;
  date: string;
  title?: string | null;
  allocations: AllocationStepDTO[];
  /** The investment that paid it; null removes the link. */
  positionId: string | null;
}

export interface UpdateIncomeBody extends Omit<IncomeBody, 'allocations'> {
  allocations: AllocationStepDTO[] | null;
}

export interface InitialBalanceBody {
  value: Money;
  title?: string | null;
}

export interface TransferBody {
  targetAccountId: string;
  value: Money;
  date: string;
  title?: string | null;
}

export interface CurrencyExchangeBody {
  targetAccountId?: string | null;
  buy: Money;
  sell: Money;
  date: string;
  title?: string | null;
}

export interface CreateAccountBody {
  budgetId: string;
  initialBalance: Money;
  name: string;
  isInvestmentAccount: boolean;
}

@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly http = inject(HttpClient);

  createAccount(body: CreateAccountBody): Observable<string> {
    return this.http.post<string>('/api/accounts', body);
  }

  updateAccount(accountId: string, name: string, isArchived: boolean, isInvestmentAccount: boolean): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}`, { id: accountId, name, isArchived, isInvestmentAccount });
  }

  moveAccount(accountId: string, sequence: number): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}/move`, { id: accountId, sequence });
  }

  updateInitialBalance(accountId: string, id: string, body: InitialBalanceBody): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}/initialBalance/${id}`, {
      id,
      accountId,
      ...body,
    });
  }

  getTransaction(accountId: string, id: string): Observable<AccountTransactionDTO> {
    return this.http.get<AccountTransactionDTO>(`/api/accounts/${accountId}/transaction/${id}`);
  }

  createExpense(accountId: string, body: ExpenseBody): Observable<string> {
    return this.http.post<string>(`/api/accounts/${accountId}/transaction`, {
      accountId,
      ...body,
    });
  }

  updateExpense(accountId: string, id: string, body: ExpenseBody): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}/transaction/${id}`, {
      id,
      accountId,
      ...body,
    });
  }

  createIncome(accountId: string, body: IncomeBody): Observable<string> {
    return this.http.post<string>(`/api/accounts/${accountId}/income`, { accountId, ...body });
  }

  updateIncome(accountId: string, id: string, body: UpdateIncomeBody): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}/income/${id}`, {
      id,
      accountId,
      ...body,
    });
  }

  deleteTransaction(accountId: string, id: string): Observable<void> {
    return this.http.delete<void>(`/api/accounts/${accountId}/transaction/${id}`);
  }

  getTransfer(accountId: string, id: string): Observable<AccountTransactionDTO> {
    return this.http.get<AccountTransactionDTO>(`/api/accounts/${accountId}/transfer/${id}`);
  }

  createTransfer(accountId: string, body: TransferBody): Observable<string> {
    return this.http.post<string>(`/api/accounts/${accountId}/transfer`, { accountId, ...body });
  }

  updateTransfer(accountId: string, id: string, body: TransferBody): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}/transfer/${id}`, {
      id,
      accountId,
      ...body,
    });
  }

  deleteTransfer(accountId: string, id: string): Observable<void> {
    return this.http.delete<void>(`/api/accounts/${accountId}/transfer/${id}`);
  }

  createCurrencyExchange(accountId: string, body: CurrencyExchangeBody): Observable<string> {
    return this.http.post<string>(`/api/accounts/${accountId}/currencyExchange`, {
      accountId,
      ...body,
    });
  }

  updateCurrencyExchange(
    accountId: string,
    id: string,
    body: CurrencyExchangeBody,
  ): Observable<void> {
    return this.http.put<void>(`/api/accounts/${accountId}/currencyExchange/${id}`, {
      id,
      accountId,
      ...body,
    });
  }
}
