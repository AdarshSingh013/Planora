import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import {
  passwordComplexityValidator,
  passwordsMatchValidator
} from '../../core/validators/password.validators';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../shared/directives/spotlight-tilt.directive';

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [DatePipe, ReactiveFormsModule, StatusBadgeComponent, TfIconComponent, SpotlightTiltDirective],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss'
})
export class ProfileComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly toastService = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly user = this.authService.currentUser;
  protected readonly roleLabel = computed(() => {
    const role = this.user()?.role;
    switch (role) {
      case 'ProjectManager':
        return 'Project Manager';
      case 'TeamMember':
        return 'Team Member';
      default:
        return role ?? 'Unknown';
    }
  });

  protected readonly initials = computed(() => {
    const name = this.user()?.fullName?.trim();
    if (!name) {
      return 'TF';
    }
    const parts = name.split(/\s+/).filter(Boolean);
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
  });

  protected readonly showCurrentPassword = signal(false);
  protected readonly showNewPassword = signal(false);
  protected readonly showConfirmPassword = signal(false);

  protected readonly savingProfile = signal(false);
  protected readonly profileSuccess = signal<string | null>(null);
  protected readonly profileError = signal<string | null>(null);

  protected readonly savingPassword = signal(false);
  protected readonly passwordSuccess = signal<string | null>(null);
  protected readonly passwordError = signal<string | null>(null);

  protected readonly profileForm = this.fb.nonNullable.group({
    fullName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(120)]]
  });

  protected readonly passwordForm = this.fb.nonNullable.group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: ['', [Validators.required, passwordComplexityValidator]],
      confirmNewPassword: ['', [Validators.required]]
    },
    {
      validators: [passwordsMatchValidator('newPassword', 'confirmNewPassword')]
    }
  );

  ngOnInit(): void {
    const existing = this.user();
    if (existing) {
      this.profileForm.patchValue({ fullName: existing.fullName });
    }

    this.authService
      .fetchCurrentUser()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (profile) => {
          this.profileForm.patchValue({ fullName: profile.fullName });
        },
        error: () => {
          // Handled by apiErrorInterceptor when unauthorized
        }
      });
  }

  protected toggleCurrentPassword(): void {
    this.showCurrentPassword.update((v) => !v);
  }

  protected toggleNewPassword(): void {
    this.showNewPassword.update((v) => !v);
  }

  protected toggleConfirmPassword(): void {
    this.showConfirmPassword.update((v) => !v);
  }

  protected hasMinLength(): boolean {
    return (this.passwordForm.controls.newPassword.value ?? '').length >= 8;
  }

  protected hasUppercase(): boolean {
    return /[A-Z]/.test(this.passwordForm.controls.newPassword.value ?? '');
  }

  protected hasLowercase(): boolean {
    return /[a-z]/.test(this.passwordForm.controls.newPassword.value ?? '');
  }

  protected hasDigit(): boolean {
    return /\d/.test(this.passwordForm.controls.newPassword.value ?? '');
  }

  protected passwordsMatch(): boolean {
    const np = this.passwordForm.controls.newPassword.value ?? '';
    const cp = this.passwordForm.controls.confirmNewPassword.value ?? '';
    return np.length > 0 && np === cp;
  }

  protected onSaveProfile(): void {
    this.profileForm.markAllAsTouched();
    if (this.profileForm.invalid || this.savingProfile()) {
      return;
    }

    this.savingProfile.set(true);
    this.profileSuccess.set(null);
    this.profileError.set(null);

    this.authService
      .updateProfile(this.profileForm.getRawValue())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.savingProfile.set(false);
          this.profileForm.patchValue({ fullName: updated.fullName });
          this.profileSuccess.set('Profile updated successfully.');
          this.toastService.success('Profile updated successfully.');
        },
        error: (err: Error) => {
          this.savingProfile.set(false);
          this.profileError.set(err.message);
        }
      });
  }

  protected onChangePassword(): void {
    this.passwordForm.markAllAsTouched();
    if (this.passwordForm.invalid || this.savingPassword()) {
      return;
    }

    this.savingPassword.set(true);
    this.passwordSuccess.set(null);
    this.passwordError.set(null);

    const { currentPassword, newPassword } = this.passwordForm.getRawValue();

    this.authService
      .changePassword({ currentPassword, newPassword })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.savingPassword.set(false);
          this.passwordForm.reset();
          this.passwordSuccess.set('Password updated successfully.');
          this.toastService.success('Password updated successfully.');
        },
        error: (err: Error) => {
          this.savingPassword.set(false);
          this.passwordError.set(err.message);
        }
      });
  }
}
