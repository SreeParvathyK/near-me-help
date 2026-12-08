// <copyright file="app.routes.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { Routes } from '@angular/router';
import { requireAuthenticatedRole } from './auth.guard';
import { DefaultLayoutComponent } from './default-layout.component';
import { APP_ROLES, ROLE_PAGES } from './workspace-navigation';

const loadWorkspacePage = () =>
  import('./workspace-page.component').then((module) => module.WorkspacePageComponent);

const roleRoutes: Routes = APP_ROLES.map((role) => ({
  path: role,
  component: DefaultLayoutComponent,
  children: [
    { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
    ...ROLE_PAGES[role].map((page) => ({
      path: page.path,
      loadComponent: loadWorkspacePage,
      canActivate: [requireAuthenticatedRole],
      data: {
        role,
        pageId: page.id,
        title: page.title,
        description: page.description,
      },
    })),
    ...(role === 'customer'
      ? [
          {
            path: 'providers/:providerId',
            loadComponent: loadWorkspacePage,
            canActivate: [requireAuthenticatedRole],
            data: {
              role: 'customer',
              pageId: 'provider-details',
              title: 'Provider details',
              description: 'Learn more about this local service professional.',
            },
          },
          {
            path: 'booking/:providerId',
            loadComponent: loadWorkspacePage,
            canActivate: [requireAuthenticatedRole],
            data: {
              role: 'customer',
              pageId: 'booking-form',
              title: 'Request a booking',
              description: 'Share a few details so the provider can prepare for your visit.',
            },
          },
        ]
      : []),
    { path: '**', redirectTo: 'dashboard' },
  ],
}));

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./public-layout.component').then((module) => module.PublicLayoutComponent),
    children: [
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () => import('./home-page.component').then((module) => module.HomePageComponent),
      },
      {
        path: 'services',
        loadComponent: loadWorkspacePage,
        data: {
          role: 'guest',
          pageId: 'customer-services',
          title: 'Find a local professional',
          description: 'Explore nearby services and compare verified providers before booking.',
        },
      },
      {
        path: 'providers/:providerId',
        loadComponent: loadWorkspacePage,
        data: {
          role: 'guest',
          pageId: 'provider-details',
          title: 'Provider details',
          description: 'Learn more about this local service professional.',
        },
      },
      {
        path: 'login',
        loadComponent: () => import('./auth-page.component').then((module) => module.AuthPageComponent),
        data: { authMode: 'login' },
      },
      {
        path: 'register/customer',
        loadComponent: () => import('./auth-page.component').then((module) => module.AuthPageComponent),
        data: { authMode: 'customer-registration' },
      },
      {
        path: 'register/provider',
        loadComponent: () => import('./auth-page.component').then((module) => module.AuthPageComponent),
        data: { authMode: 'provider-registration' },
      },
    ],
  },
  ...roleRoutes,
  { path: '**', redirectTo: '' },
];
