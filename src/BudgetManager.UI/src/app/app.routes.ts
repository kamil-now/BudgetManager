import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './auth/auth.guard';
import { TranslationKey } from './i18n/i18n';

const title = (key: TranslationKey) => ({ title: key });

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./login/login').then((m) => m.Login),
    canActivate: [guestGuard],
  },
  {
    path: 'register',
    loadComponent: () => import('./register/register').then((m) => m.Register),
    canActivate: [guestGuard],
  },
  {
    path: 'new-budget',
    loadComponent: () => import('./new-budget/new-budget').then((m) => m.NewBudget),
    canActivate: [authGuard],
  },
  {
    path: 'close-budget',
    loadComponent: () => import('./new-budget/new-budget').then((m) => m.NewBudget),
    canActivate: [authGuard],
    data: { closing: true },
  },
  {
    path: '',
    loadComponent: () => import('./shell/shell').then((m) => m.Shell),
    canActivate: [authGuard],
    children: [
      {
        path: 'dashboard',
        loadComponent: () => import('./dashboard/dashboard').then((m) => m.Dashboard),
        data: title('nav.dashboard'),
      },
      { path: 'transactions', redirectTo: 'dashboard' },
      { path: 'budgets', redirectTo: 'dashboard' },
      {
        path: 'statistics',
        loadComponent: () => import('./statistics/statistics').then((m) => m.Statistics),
        data: title('nav.statistics'),
      },
      {
        path: 'settings',
        loadComponent: () => import('./settings/settings').then((m) => m.Settings),
        data: title('nav.settings'),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
