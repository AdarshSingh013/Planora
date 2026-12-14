import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { apiErrorInterceptor } from '../../../core/interceptors/api-error.interceptor';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  let component: LoginComponent;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    sessionStorage.clear();

    await TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting()
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(LoginComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('validates required email and password fields', () => {
    const form = (component as unknown as { form: { invalid: boolean; controls: { email: { setValue: (v: string) => void; invalid: boolean } } } }).form;
    expect(form.invalid).toBe(true);

    form.controls.email.setValue('not-an-email');
    expect(form.controls.email.invalid).toBe(true);
  });

  it('navigates to /dashboard on successful login', () => {
    const navigateSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    const internal = component as unknown as {
      form: { setValue: (v: { email: string; password: string }) => void };
      onSubmit: () => void;
    };

    internal.form.setValue({ email: 'ada@taskflow.local', password: 'Password123!' });
    internal.onSubmit();

    const req = httpMock.expectOne('/api/auth/login');
    req.flush({
      accessToken: 'header.' + btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 3600 })) + '.sig',
      expiresAtUtc: '2026-12-09T13:00:00Z',
      user: {
        id: 1,
        fullName: 'Ada Lovelace',
        email: 'ada@taskflow.local',
        role: 'TeamMember',
        isActive: true,
        createdAt: '2026-12-09T00:00:00Z'
      }
    });

    expect(navigateSpy).toHaveBeenCalledWith('/dashboard');
  });

  it('displays error message when login fails', () => {
    const internal = component as unknown as {
      form: { setValue: (v: { email: string; password: string }) => void };
      onSubmit: () => void;
      errorMessage: () => string | null;
    };

    internal.form.setValue({ email: 'ada@taskflow.local', password: 'WrongPassword!' });
    internal.onSubmit();

    const req = httpMock.expectOne('/api/auth/login');
    req.flush(
      { title: 'Invalid credentials', detail: 'Invalid email or password.' },
      { status: 401, statusText: 'Unauthorized' }
    );

    expect(internal.errorMessage()).toBe('Invalid email or password.');
  });
});
