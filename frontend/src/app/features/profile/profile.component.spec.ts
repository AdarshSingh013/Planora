import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ProfileComponent } from './profile.component';

describe('ProfileComponent', () => {
  let fixture: ComponentFixture<ProfileComponent>;
  let component: ProfileComponent;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProfileComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    const authService = TestBed.inject(AuthService);
    authService.currentUser.set({
      id: 1,
      fullName: 'Ada Lovelace',
      email: 'ada@taskflow.local',
      role: 'TeamMember',
      isActive: true,
      createdAt: '2026-12-09T00:00:00Z'
    });

    fixture = TestBed.createComponent(ProfileComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    const meReq = httpMock.expectOne('/api/auth/me');
    meReq.flush({
      id: 1,
      fullName: 'Ada Lovelace',
      email: 'ada@taskflow.local',
      role: 'TeamMember',
      isActive: true,
      createdAt: '2026-12-09T00:00:00Z'
    });
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('renders user initials avatar and identity card', () => {
    const avatar = fixture.nativeElement.querySelector('.tf-identity-avatar') as HTMLElement | null;
    expect(avatar?.textContent?.trim()).toBe('AL');
  });

  it('updates fullName via PUT /api/auth/me', () => {
    const internal = component as unknown as {
      profileForm: { setValue: (v: { fullName: string }) => void };
      onSaveProfile: () => void;
      profileSuccess: () => string | null;
    };

    internal.profileForm.setValue({ fullName: 'Ada King' });
    internal.onSaveProfile();

    const req = httpMock.expectOne('/api/auth/me');
    expect(req.request.method).toBe('PUT');
    req.flush({
      id: 1,
      fullName: 'Ada King',
      email: 'ada@taskflow.local',
      role: 'TeamMember',
      isActive: true,
      createdAt: '2026-12-09T00:00:00Z'
    });

    expect(internal.profileSuccess()).toBe('Profile updated successfully.');
  });

  it('toggles password visibility and updates live requirement pills', () => {
    const newInput = fixture.nativeElement.querySelector('#newPassword') as HTMLInputElement;
    expect(newInput.type).toBe('password');

    const toggleBtn = fixture.nativeElement.querySelector('button[aria-label="Show new password"]') as HTMLButtonElement;
    toggleBtn.click();
    fixture.detectChanges();
    expect(newInput.type).toBe('text');

    newInput.value = 'StrongPass1';
    newInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const metPills = fixture.nativeElement.querySelectorAll('.tf-rule-pill.tf-rule-met');
    expect(metPills.length).toBe(4);
  });
});
