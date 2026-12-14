import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ProjectStatus } from '../../../core/models/project.models';
import { UserListItem } from '../../../core/models/user.models';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectService } from '../../../core/services/project.service';
import { UserService } from '../../../core/services/user.service';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';

const dateRangeValidator: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const start = group.get('startDate')?.value;
  const end = group.get('endDate')?.value;
  if (!start || !end) {
    return null;
  }
  return end >= start ? null : { invalidDateRange: true };
};

@Component({
  selector: 'app-project-form',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, TfIconComponent],
  templateUrl: './project-form.component.html',
  styleUrl: './project-form.component.scss'
})
export class ProjectFormComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly projectService = inject(ProjectService);
  private readonly userService = inject(UserService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly projectId = signal<number | null>(null);
  protected readonly isEditMode = computed(() => this.projectId() !== null);
  protected readonly isAdmin = computed(() => this.authService.currentUser()?.role === 'Admin');

  protected readonly statuses: readonly { value: ProjectStatus; label: string }[] = [
    { value: 'Planning', label: 'Planning' },
    { value: 'Active', label: 'Active' },
    { value: 'Completed', label: 'Completed' },
    { value: 'OnHold', label: 'On Hold' }
  ];

  protected readonly managers = signal<UserListItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group(
    {
      projectName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(150)]],
      description: ['', [Validators.maxLength(2000)]],
      startDate: ['', [Validators.required]],
      endDate: ['', [Validators.required]],
      status: ['Planning' as ProjectStatus, [Validators.required]],
      managerId: [0]
    },
    { validators: [dateRangeValidator] }
  );

  ngOnInit(): void {
    const rawId = this.route.snapshot.paramMap.get('id');
    const parsedId = rawId ? Number(rawId) : null;

    if (this.isAdmin()) {
      this.loadManagers();
      const myId = this.authService.currentUser()?.id ?? 0;
      this.form.controls.managerId.setValue(myId);
    }

    if (parsedId && !Number.isNaN(parsedId)) {
      this.projectId.set(parsedId);
      this.loadProject(parsedId);
    }
  }

  protected onSubmit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const raw = this.form.getRawValue();
    const payload = {
      projectName: raw.projectName,
      description: raw.description,
      startDate: raw.startDate,
      endDate: raw.endDate,
      status: raw.status,
      ...(this.isAdmin() && raw.managerId > 0 ? { managerId: Number(raw.managerId) } : {})
    };

    const id = this.projectId();
    const request$ = id
      ? this.projectService.updateProject(id, payload)
      : this.projectService.createProject(payload);

    request$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => {
        this.submitting.set(false);
        void this.router.navigate(['/projects', saved.id]);
      },
      error: (err: Error) => {
        this.submitting.set(false);
        this.errorMessage.set(err.message);
      }
    });
  }

  private loadManagers(): void {
    this.userService
      .getUsers('', 1, 100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          const eligible = result.items.filter(
            (u) => u.isActive && (u.role === 'Admin' || u.role === 'ProjectManager')
          );
          this.managers.set(eligible);
        },
        error: () => {
          // Handled cleanly if unavailable
        }
      });
  }

  private loadProject(id: number): void {
    this.loading.set(true);
    this.projectService
      .getProjectById(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (project) => {
          this.loading.set(false);
          if (!project.canManage) {
            this.errorMessage.set('You do not have permission to edit this project.');
            return;
          }

          this.form.patchValue({
            projectName: project.projectName,
            description: project.description,
            startDate: project.startDate,
            endDate: project.endDate,
            status: project.status,
            managerId: project.managerId
          });
        },
        error: (err: Error) => {
          this.loading.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }
}
