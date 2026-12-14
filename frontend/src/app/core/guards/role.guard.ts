import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { UserRole } from '../models/auth.models';
import { AuthService } from '../services/auth.service';

export const roleGuard: CanActivateFn = (route, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const allowedRoles = route.data['roles'] as UserRole[] | undefined;

  return authService.initializeSession().pipe(
    map((user) => {
      if (!user) {
        return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
      }

      if (!allowedRoles || allowedRoles.length === 0 || allowedRoles.includes(user.role)) {
        return true;
      }

      authService.setAccessDenied('You do not have permission to access that section.');
      return router.createUrlTree(['/dashboard']);
    })
  );
};
