import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, FormsModule, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TaskComment } from '../../../core/models/comment.models';
import { TaskDetail, TaskItemStatus } from '../../../core/models/task.models';
import { CommentService } from '../../../core/services/comment.service';
import { TaskService } from '../../../core/services/task.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../../shared/directives/spotlight-tilt.directive';
import {
  TASK_STATUS_OPTIONS,
  formatTaskStatus,
  taskPriorityTone,
  taskStatusTone
} from '../task-labels';

function nonWhitespaceValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (typeof value !== 'string' || value.trim().length === 0) {
    return { whitespace: true };
  }
  return null;
}

@Component({
  selector: 'app-task-detail',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    ConfirmDialogComponent,
    StatusBadgeComponent,
    TfIconComponent,
    SpotlightTiltDirective
  ],
  templateUrl: './task-detail.component.html',
  styleUrl: './task-detail.component.scss'
})
export class TaskDetailComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly taskService = inject(TaskService);
  private readonly commentService = inject(CommentService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly statusOptions = TASK_STATUS_OPTIONS;
  protected readonly formatStatus = formatTaskStatus;
  protected readonly statusTone = taskStatusTone;
  protected readonly priorityTone = taskPriorityTone;

  protected readonly task = signal<TaskDetail | null>(null);
  protected selectedStatus: TaskItemStatus = 'ToDo';

  protected readonly comments = signal<TaskComment[]>([]);
  protected readonly loadingComments = signal(false);
  protected readonly postingComment = signal(false);
  protected readonly commentError = signal<string | null>(null);

  protected readonly commentForm = this.fb.nonNullable.group({
    message: ['', [Validators.required, nonWhitespaceValidator, Validators.maxLength(2000)]]
  });

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly confirmDeleteTask = signal(false);

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!id || Number.isNaN(id)) {
      this.errorMessage.set('Invalid task ID.');
      this.loading.set(false);
      return;
    }

    this.loadTask(id);
  }

  protected onUpdateStatus(): void {
    const current = this.task();
    if (!current || !current.canChangeStatus || this.busy() || this.selectedStatus === current.status) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.taskService
      .updateTaskStatus(current.id, this.selectedStatus)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.task.set(updated);
          this.selectedStatus = updated.status;
          this.successMessage.set(`Status updated to ${this.formatStatus(updated.status)}.`);
        },
        error: (err: Error) => {
          this.busy.set(false);
          this.selectedStatus = current.status;
          this.errorMessage.set(err.message);
        }
      });
  }

  protected onAddComment(): void {
    const current = this.task();
    this.commentForm.markAllAsTouched();
    if (!current || this.commentForm.invalid || this.postingComment()) {
      return;
    }

    this.postingComment.set(true);
    this.commentError.set(null);

    const message = this.commentForm.controls.message.value.trim();

    this.commentService
      .addComment(current.id, message)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.postingComment.set(false);
          this.comments.update((list) => [...list, created]);
          this.commentForm.reset();
        },
        error: (err: Error) => {
          this.postingComment.set(false);
          this.commentError.set(err.message);
        }
      });
  }

  protected confirmDelete(): void {
    const current = this.task();
    if (!current || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);

    this.taskService
      .deleteTask(current.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.confirmDeleteTask.set(false);
          void this.router.navigate(['/tasks']);
        },
        error: (err: Error) => {
          this.busy.set(false);
          this.confirmDeleteTask.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }

  private loadTask(id: number): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.taskService
      .getTaskById(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => {
          this.task.set(detail);
          this.selectedStatus = detail.status;
          this.loading.set(false);
          this.loadComments(id);
        },
        error: (err: Error) => {
          this.errorMessage.set(err.message);
          this.loading.set(false);
        }
      });
  }

  private loadComments(taskId: number): void {
    this.loadingComments.set(true);
    this.commentError.set(null);

    this.commentService
      .getComments(taskId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (items) => {
          this.comments.set(items);
          this.loadingComments.set(false);
        },
        error: (err: Error) => {
          this.loadingComments.set(false);
          this.commentError.set(err.message);
        }
      });
  }
}
