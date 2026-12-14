import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ProjectSummary } from '../../../core/models/project.models';
import { TaskItemStatus, TaskPriority, TaskSummary } from '../../../core/models/task.models';
import { UserListItem } from '../../../core/models/user.models';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectService } from '../../../core/services/project.service';
import { TaskService } from '../../../core/services/task.service';
import { UserService } from '../../../core/services/user.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../../shared/directives/spotlight-tilt.directive';
import {
  TASK_PRIORITY_OPTIONS,
  TASK_STATUS_OPTIONS,
  formatTaskStatus,
  taskPriorityTone,
  taskStatusTone
} from '../task-labels';

@Component({
  selector: 'app-tasks-list',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    ConfirmDialogComponent,
    PaginationComponent,
    StatusBadgeComponent,
    TfIconComponent,
    SpotlightTiltDirective
  ],
  templateUrl: './tasks-list.component.html',
  styleUrl: './tasks-list.component.scss'
})
export class TasksListComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly taskService = inject(TaskService);
  private readonly projectService = inject(ProjectService);
  private readonly userService = inject(UserService);
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly canCreate = computed(() => {
    const role = this.currentUser()?.role;
    return role === 'Admin' || role === 'ProjectManager';
  });

  protected readonly statusOptions = TASK_STATUS_OPTIONS;
  protected readonly priorityOptions = TASK_PRIORITY_OPTIONS;
  protected readonly formatStatus = formatTaskStatus;
  protected readonly statusTone = taskStatusTone;
  protected readonly priorityTone = taskPriorityTone;

  protected readonly tasks = signal<TaskSummary[]>([]);
  protected readonly projects = signal<ProjectSummary[]>([]);
  protected readonly assignees = signal<UserListItem[]>([]);

  protected readonly page = signal(1);
  protected readonly pageSize = 10;
  protected readonly totalCount = signal(0);

  protected searchTerm = '';
  protected selectedProjectId: number | null = null;
  protected selectedStatus: TaskItemStatus | '' = '';
  protected selectedPriority: TaskPriority | '' = '';
  protected selectedAssigneeId: number | null = null;
  protected dueFrom = '';
  protected dueTo = '';

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly taskToDelete = signal<TaskSummary | null>(null);

  private readonly managedProjectIds = computed(() => {
    const user = this.currentUser();
    if (!user) {
      return new Set<number>();
    }
    if (user.role === 'Admin') {
      return new Set(this.projects().map((p) => p.id));
    }
    if (user.role === 'ProjectManager') {
      return new Set(this.projects().filter((p) => p.managerId === user.id).map((p) => p.id));
    }
    return new Set<number>();
  });

  ngOnInit(): void {
    const queryProjectId = this.route.snapshot.queryParamMap.get('projectId');
    if (queryProjectId && !Number.isNaN(Number(queryProjectId))) {
      this.selectedProjectId = Number(queryProjectId);
    }

    this.loadFilterOptions();
    this.loadTasks();
  }

  protected loadTasks(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.taskService
      .getTasks({
        search: this.searchTerm,
        projectId: this.selectedProjectId,
        status: this.selectedStatus,
        priority: this.selectedPriority,
        assignedTo: this.selectedAssigneeId,
        dueFrom: this.dueFrom || undefined,
        dueTo: this.dueTo || undefined,
        page: this.page(),
        pageSize: this.pageSize
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.tasks.set(result.items);
          this.totalCount.set(result.totalCount);
          this.loading.set(false);
        },
        error: (err: Error) => {
          this.errorMessage.set(err.message);
          this.loading.set(false);
        }
      });
  }

  protected onApplyFilters(): void {
    this.page.set(1);
    this.loadTasks();
  }

  protected onClearFilters(): void {
    this.searchTerm = '';
    this.selectedProjectId = null;
    this.selectedStatus = '';
    this.selectedPriority = '';
    this.selectedAssigneeId = null;
    this.dueFrom = '';
    this.dueTo = '';
    this.page.set(1);
    this.loadTasks();
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.loadTasks();
  }

  protected canManageTask(task: TaskSummary): boolean {
    const user = this.currentUser();
    if (!user) {
      return false;
    }
    if (user.role === 'Admin') {
      return true;
    }
    return user.role === 'ProjectManager' && this.managedProjectIds().has(task.projectId);
  }

  protected canChangeStatus(task: TaskSummary): boolean {
    const user = this.currentUser();
    if (!user) {
      return false;
    }
    return this.canManageTask(task) || task.assignedTo === user.id;
  }

  protected onQuickStatusChange(task: TaskSummary, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const nextStatus = select.value as TaskItemStatus;
    if (!nextStatus || nextStatus === task.status || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.taskService
      .updateTaskStatus(task.id, nextStatus)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.tasks.update((list) =>
            list.map((item) => (item.id === updated.id ? updated : item))
          );
          this.successMessage.set(`Updated "${updated.title}" to ${this.formatStatus(updated.status)}.`);
        },
        error: (err: Error) => {
          this.busy.set(false);
          select.value = task.status;
          this.errorMessage.set(err.message);
        }
      });
  }

  protected confirmDelete(): void {
    const target = this.taskToDelete();
    if (!target || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.taskService
      .deleteTask(target.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.taskToDelete.set(null);
          this.successMessage.set(`Task "${target.title}" was deleted.`);
          this.loadTasks();
        },
        error: (err: Error) => {
          this.busy.set(false);
          this.taskToDelete.set(null);
          this.errorMessage.set(err.message);
        }
      });
  }

  private loadFilterOptions(): void {
    this.projectService
      .getProjects('', '', 1, 100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => this.projects.set(res.items),
        error: () => {}
      });

    const user = this.currentUser();
    if (user?.role === 'Admin' || user?.role === 'ProjectManager') {
      this.userService
        .getUsers('', 1, 100)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (res) =>
            this.assignees.set(res.items.filter((u) => u.isActive === undefined || u.isActive)),
          error: () => {}
        });
    } else if (user) {
      this.assignees.set([{ id: user.id, fullName: `${user.fullName} (Me)`, email: user.email }]);
    }
  }
}
