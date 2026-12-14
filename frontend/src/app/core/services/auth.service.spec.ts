import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthResponse, UserProfile } from '../models/auth.models';
import { AuthService } from './auth.service';

function createJwtWithExp(expSecondsFromNow: number): string {
  const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const payload = btoa(
    JSON.stringify({
      sub: '1',
      exp: Math.floor(Date.now() / 1000) + expSecondsFromNow
    })
  );
  return `${header}.${payload}.signature`;
}

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let router: Router;

  const sampleUser: UserProfile = {
    id: 1,
    fullName: 'Ada Lovelace',
    email: 'ada@taskflow.local',
    role: 'TeamMember',
    isActive: true,
    createdAt: '2026-12-09T00:00:00Z'
  };

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
    localStorage.clear();
  });

  it('stores JWT only in sessionStorage on login and clears it on logout', () => {
    const token = createJwtWithExp(3600);
    const authResponse: AuthResponse = {
      accessToken: token,
      expiresAtUtc: '2026-12-09T13:00:00Z',
      user: sampleUser
    };

    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    service.login({ email: 'ada@taskflow.local', password: 'Password123!' }).subscribe((res) => {
      expect(res.user.email).toBe('ada@taskflow.local');
    });

    const req = httpMock.expectOne('/api/auth/login');
    expect(req.request.method).toBe('POST');
    req.flush(authResponse);

    expect(sessionStorage.getItem('taskflow_access_token')).toBe(token);
    expect(localStorage.length).toBe(0);
    expect(service.isAuthenticated()).toBe(true);
    expect(service.currentUser()?.fullName).toBe('Ada Lovelace');

    service.logout();

    expect(sessionStorage.getItem('taskflow_access_token')).toBeNull();
    expect(service.currentUser()).toBeNull();
    expect(service.isAuthenticated()).toBe(false);
    expect(navigateSpy).toHaveBeenCalledWith(['/login']);
  });

  it('rejects and clears expired JWT tokens', () => {
    const expiredToken = createJwtWithExp(-60);
    sessionStorage.setItem('taskflow_access_token', expiredToken);

    expect(service.hasValidToken()).toBe(false);
    expect(service.getToken()).toBeNull();
    expect(sessionStorage.getItem('taskflow_access_token')).toBeNull();
  });

  it('updates currentUser signal on profile update', () => {
    const updatedUser: UserProfile = { ...sampleUser, fullName: 'Ada King' };

    service.updateProfile({ fullName: 'Ada King' }).subscribe((user) => {
      expect(user.fullName).toBe('Ada King');
    });

    const req = httpMock.expectOne('/api/auth/me');
    expect(req.request.method).toBe('PUT');
    req.flush(updatedUser);

    expect(service.currentUser()?.fullName).toBe('Ada King');
  });
});
