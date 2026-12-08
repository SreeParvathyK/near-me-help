// <copyright file="auth.guard.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthSessionService } from './core/auth/auth-session.service';
import { isAppRole } from './workspace-navigation';

export const requireAuthenticatedRole: CanActivateFn = (route, state) => {
  const requiredRole = route.data['role'];
  const auth = inject(AuthSessionService);
  const router = inject(Router);

  if (typeof requiredRole !== 'string' || !isAppRole(requiredRole)) {
    return router.createUrlTree(['/']);
  }

  if (auth.hasRole(requiredRole)) {
    return true;
  }

  if (!auth.isAuthenticated()) {
    return router.createUrlTree(['/login'], {
      queryParams: {
        returnUrl: state.url,
        requiredRole,
      },
    });
  }

  const fallbackRole = auth.workspaceRoles()[0];
  return router.createUrlTree(fallbackRole ? [`/${fallbackRole}/dashboard`] : ['/'], {
    queryParams: {
      accessDenied: requiredRole,
    },
  });
};
