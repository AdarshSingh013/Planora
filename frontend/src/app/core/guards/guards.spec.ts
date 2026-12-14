import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { firstValueFrom, isObservable, of } from 'rxjs';
import { UserProfile } from '../models/auth.models';
import { AuthService } from '../services/auth.service';
import { authGuard } from './auth.guard';
import { roleGuard } from './role.guard';

describe('authGuard and roleGuard', () => {
  let authService: AuthService;

  const memberUser: UserProfile = {
    id: 1,
    fullName: 'Team Member',
    email: 'member@taskflow.local',
    role: 'TeamMember',
    isActive: true,
    createdAt: '2026-12-09T00:00:00Z'
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    authService = TestBed.inject(AuthService);
  });

  it('authGuard redirects unauthenticated users to /login with returnUrl', async () => {
    vi.spyOn(authService, 'hasValidToken').mockReturnValue(false);

    const route = new ActivatedRouteSnapshot();
    const state = { url: '/profile' } as RouterStateSnapshot;

    const result = TestBed.runInInjectionContext(() => authGuard(route, state));
    expect(result instanceof UrlTree).toBe(true);
    expect((result as UrlTree).toString()).toBe('/login?returnUrl=%2Fprofile');
  });

  it('authGuard allows authenticated user', () => {
    vi.spyOn(authService, 'hasValidToken').mockReturnValue(true);
    authService.currentUser.set(memberUser);

    const result = TestBed.runInInjectionContext(() =>
      authGuard(new ActivatedRouteSnapshot(), { url: '/dashboard' } as RouterStateSnapshot)
    );
    expect(result).toBe(true);
  });

  it('roleGuard blocks unauthorized roles and sets accessDeniedMessage', async () => {
    vi.spyOn(authService, 'initializeSession').mockReturnValue(of(memberUser));

    const route = new ActivatedRouteSnapshot();
    route.data = { roles: ['Admin'] };

    const raw = TestBed.runInInjectionContext(() =>
      roleGuard(route, { url: '/admin' } as RouterStateSnapshot)
    );
    const result = isObservable(raw) ? await firstValueFrom(raw) : raw;

    expect(result instanceof UrlTree).toBe(true);
    expect((result as UrlTree).toString()).toBe('/dashboard');
    expect(authService.accessDeniedMessage()).toContain('permission');
  });

  it('roleGuard allows matching roles', async () => {
    vi.spyOn(authService, 'initializeSession').mockReturnValue(of({ ...memberUser, role: 'Admin' }));

    const route = new ActivatedRouteSnapshot();
    route.data = { roles: ['Admin'] };

    const raw = TestBed.runInInjectionContext(() =>
      roleGuard(route, { url: '/admin' } as RouterStateSnapshot)
    );
    const result = isObservable(raw) ? await firstValueFrom(raw) : raw;

    expect(result).toBe(true);
  });
});
