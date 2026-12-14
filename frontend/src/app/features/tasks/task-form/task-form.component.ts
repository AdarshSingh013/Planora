import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ProjectMember, ProjectSummary } from '../../../core/models/project.models';
import { TaskItemStatus, TaskPriority } from '../../../core/models/task.models';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectService } from '../../../core/services/project.service';
import { TaskService } from '../../../core/services/task.service';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { TASK_PRIORITY_OPTIONS, TASK_STATUS_OPTIONS } from '../task-labels';

@Component({
  selector: 'app-task-form',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, TfIconComponent],
  templateUrl: './task-form.component.html',
  styleUrl: './task-form.component.scss'
})
export class TaskFormComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly projectService = inject(ProjectService);
  private readonly taskService = inject(TaskService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly taskId = signal<number | null>(null);
  protected readonly isEditMode = computed(() => this.taskId() !== null);

  protected readonly priorityOptions = TASK_PRIORITY_OPTIONS;
  protected readonly statusOptions = TASK_STATUS_OPTIONS;

  protected readonly manageableProjects = signal<ProjectSummary[]>([]);
  protected readonly projectMembers = signal<ProjectMember[]>([]);
  protected readonly editProjectName = signal<string>('');
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(200)]],
    description: ['', [Validators.maxLength(4000)]],
    projectId: [0, [Validators.required, Validators.min(1)]],
    assignedTo: [null as number | null],
    priority: ['Medium' as TaskPriority, [Validators.required]],
    status: ['ToDo' as TaskItemStatus],
    dueDate: ['']
  });

  ngOnInit(): void {
    const rawId = this.route.snapshot.paramMap.get('id');
    const parsedId = rawId ? Number(rawId) : null;

    if (parsedId && !Number.isNaN(parsedId)) {
      this.taskId.set(parsedId);
      this.loadTask(parsedId);
      return;
    }

    const queryProjectId = Number(this.route.snapshot.queryParamMap.get('projectId') ?? 0);
    this.loadManageableProjects(queryProjectId);
  }

  protected onProjectChange(): void {
    const projectId = Number(this.form.controls.projectId.value);
    this.form.controls.assignedTo.setValue(null);

    if (projectId > 0) {
      this.loadMembers(projectId);
    } else {
      this.projectMembers.set([]);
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
    const assignedTo = raw.assignedTo ? Number(raw.assignedTo) : null;
    const dueDate = raw.dueDate ? raw.dueDate : null;

    const id = this.taskId();
    const request$ = id
      ? this.taskService.updateTask(id, {
          title: raw.title,
          description: raw.description,
          assignedTo,
          priority: raw.priority,
          status: raw.status,
          dueDate
        })
      : this.taskService.createTask({
          title: raw.title,
          description: raw.description,
          projectId: Number(raw.projectId),
          assignedTo,
          priority: raw.priority,
          dueDate
        });

    request$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => {
        this.submitting.set(false);
        void this.router.navigate(['/tasks', saved.id]);
      },
      error: (err: Error) => {
        this.submitting.set(false);
        this.errorMessage.set(err.message);
      }
    });
  }

  private loadManageableProjects(preselectedProjectId: number): void {
    this.loading.set(true);
    this.projectService
      .getProjects('', '', 1, 100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          const user = this.authService.currentUser();
          const eligible =
            user?.role === 'Admin'
              ? res.items
              : res.items.filter((p) => p.managerId === user?.id);

          this.manageableProjects.set(eligible);
          this.loading.set(false);

          const initial =
            eligible.find((p) => p.id === preselectedProjectId)?.id ?? eligible[0]?.id ?? 0;

          if (initial > 0) {
            this.form.controls.projectId.setValue(initial);
            this.loadMembers(initial);
          }
        },
        error: (err: Error) => {
          this.loading.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }

  private loadTask(id: number): void {
    this.loading.set(true);
    this.taskService
      .getTaskById(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (task) => {
          this.loading.set(false);
          if (!task.canManage) {
            this.errorMessage.set('You do not have permission to edit this task.');
            return;
          }

          this.editProjectName.set(task.projectName);
          this.form.patchValue({
            title: task.title,
            description: task.description,
            projectId: task.projectId,
            assignedTo: task.assignedTo,
            priority: task.priority,
            status: task.status,
            dueDate: task.dueDate ?? ''
          });
          this.loadMembers(task.projectId);
        },
        error: (err: Error) => {
          this.loading.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }

  private loadMembers(projectId: number): void {
    this.projectService
      .getMembers(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (members) => {
          this.projectMembers.set(members);
        },
        error: () => {
          this.projectMembers.set([]);
        }
      });
  }
}
