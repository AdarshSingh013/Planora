import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { apiErrorInterceptor } from './api-error.interceptor';

describe('apiErrorInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let authService: AuthService;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting()
      ]
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    authService = TestBed.inject(AuthService);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('clears session and redirects to /login on 401 when not already on auth route', () => {
    const clearSpy = vi.spyOn(authService, 'clearSession');
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/dashboard');

    let caughtError: Error | undefined;
    http.get('/api/auth/me').subscribe({
      error: (err: Error) => {
        caughtError = err;
      }
    });

    const req = httpMock.expectOne('/api/auth/me');
    req.flush({ title: 'Unauthorized', detail: 'Token expired.' }, { status: 401, statusText: 'Unauthorized' });

    expect(clearSpy).toHaveBeenCalled();
    expect(navigateSpy).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/dashboard' } });
    expect(caughtError?.message).toBe('Token expired.');
  });

  it('avoids redirect loop when already on /login', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/login');

    http.get('/api/auth/me').subscribe({ error: () => {} });

    const req = httpMock.expectOne('/api/auth/me');
    req.flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(navigateSpy).not.toHaveBeenCalled();
  });

  it('sets accessDeniedMessage on 403 responses', () => {
    http.get('/api/admin-resource').subscribe({ error: () => {} });

    const req = httpMock.expectOne('/api/admin-resource');
    req.flush({ detail: 'Admin role required.' }, { status: 403, statusText: 'Forbidden' });

    expect(authService.accessDeniedMessage()).toBe('Admin role required.');
  });
});
