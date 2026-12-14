import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, of, tap } from 'rxjs';
import {
  AuthResponse,
  ChangePasswordRequest,
  LoginRequest,
  RegisterRequest,
  UpdateProfileRequest,
  UserProfile
} from '../models/auth.models';
import { ApiService } from './api.service';

const TOKEN_STORAGE_KEY = 'taskflow_access_token';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  readonly currentUser = signal<UserProfile | null>(null);
  readonly accessDeniedMessage = signal<string | null>(null);
  readonly isAuthenticated = computed(() => this.hasValidToken() && this.currentUser() !== null);

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.api
      .post<RegisterRequest, AuthResponse>('/auth/register', request)
      .pipe(tap((response) => this.setSession(response)));
  }

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.api
      .post<LoginRequest, AuthResponse>('/auth/login', request)
      .pipe(tap((response) => this.setSession(response)));
  }

  fetchCurrentUser(): Observable<UserProfile> {
    return this.api
      .get<UserProfile>('/auth/me')
      .pipe(tap((user) => this.currentUser.set(user)));
  }

  updateProfile(request: UpdateProfileRequest): Observable<UserProfile> {
    return this.api
      .put<UpdateProfileRequest, UserProfile>('/auth/me', request)
      .pipe(tap((user) => this.currentUser.set(user)));
  }

  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.api.put<ChangePasswordRequest, void>('/auth/me/password', request);
  }

  initializeSession(): Observable<UserProfile | null> {
    if (!this.hasValidToken()) {
      this.clearSession();
      return of(null);
    }

    const existingUser = this.currentUser();
    if (existingUser) {
      return of(existingUser);
    }

    return this.fetchCurrentUser().pipe(
      catchError(() => {
        this.clearSession();
        return of(null);
      })
    );
  }

  logout(redirectToLogin = true): void {
    this.clearSession();
    if (redirectToLogin) {
      void this.router.navigate(['/login']);
    }
  }

  clearSession(): void {
    sessionStorage.removeItem(TOKEN_STORAGE_KEY);
    this.currentUser.set(null);
  }

  getToken(): string | null {
    return this.hasValidToken() ? sessionStorage.getItem(TOKEN_STORAGE_KEY) : null;
  }

  hasValidToken(): boolean {
    const token = sessionStorage.getItem(TOKEN_STORAGE_KEY);
    if (!token) {
      return false;
    }

    const exp = this.extractTokenExpiration(token);
    if (exp === null || Date.now() >= exp * 1000) {
      sessionStorage.removeItem(TOKEN_STORAGE_KEY);
      return false;
    }

    return true;
  }

  setAccessDenied(message: string): void {
    this.accessDeniedMessage.set(message);
  }

  clearAccessDenied(): void {
    this.accessDeniedMessage.set(null);
  }

  private setSession(response: AuthResponse): void {
    sessionStorage.setItem(TOKEN_STORAGE_KEY, response.accessToken);
    this.currentUser.set(response.user);
    this.accessDeniedMessage.set(null);
  }

  private extractTokenExpiration(token: string): number | null {
    try {
      const parts = token.split('.');
      if (parts.length !== 3) {
        return null;
      }

      const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
      const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
      const payload = JSON.parse(atob(padded)) as { exp?: unknown };
      return typeof payload.exp === 'number' ? payload.exp : null;
    } catch {
      return null;
    }
  }
}
