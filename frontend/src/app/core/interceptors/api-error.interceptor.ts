import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

interface ProblemDetailsPayload {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

export const apiErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      const isAuthCredentialRequest =
        req.url.endsWith('/auth/login') || req.url.endsWith('/auth/register');

      if (error.status === 401 && !isAuthCredentialRequest) {
        authService.clearSession();
        const currentUrl = router.url;
        if (!currentUrl.startsWith('/login') && !currentUrl.startsWith('/register')) {
          void router.navigate(['/login'], { queryParams: { returnUrl: currentUrl } });
        }
      }

      if (error.status === 403) {
        const message = extractProblemMessage(error) || 'Access denied. You do not have permission to perform this action.';
        authService.setAccessDenied(message);
      }

      const message =
        error.status === 0
          ? 'Unable to reach the TaskFlow API. Ensure the backend server is running.'
          : extractProblemMessage(error) || error.message || 'An unexpected API error occurred.';

      return throwError(() => new Error(message));
    })
  );
};

function extractProblemMessage(error: HttpErrorResponse): string | null {
  const payload = error.error as ProblemDetailsPayload | string | null;
  if (!payload || typeof payload === 'string') {
    return typeof payload === 'string' && payload.trim().length > 0 ? payload : null;
  }

  if (payload.errors) {
    const firstErrors = Object.values(payload.errors).flat();
    if (firstErrors.length > 0) {
      return firstErrors.join(' ');
    }
  }

  return payload.detail || payload.title || null;
}
