import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ProjectDetail, ProjectMember, ProjectStatus } from '../../../core/models/project.models';
import { UserListItem } from '../../../core/models/user.models';
import { ProjectService } from '../../../core/services/project.service';
import { UserService } from '../../../core/services/user.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { BadgeTone, StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../../shared/directives/spotlight-tilt.directive';

@Component({
  selector: 'app-project-detail',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    ConfirmDialogComponent,
    StatusBadgeComponent,
    TfIconComponent,
    SpotlightTiltDirective
  ],
  templateUrl: './project-detail.component.html',
  styleUrl: './project-detail.component.scss'
})
export class ProjectDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly projectService = inject(ProjectService);
  private readonly userService = inject(UserService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly project = signal<ProjectDetail | null>(null);
  protected readonly activeUsers = signal<UserListItem[]>([]);
  protected selectedUserId = 0;

  protected readonly availableUsersToAdd = computed(() => {
    const memberIds = new Set(this.project()?.members.map((m) => m.userId) ?? []);
    return this.activeUsers().filter(
      (u) => !memberIds.has(u.id) && (u.isActive === undefined || u.isActive)
    );
  });

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected readonly confirmDeleteProject = signal(false);
  protected readonly memberToRemove = signal<ProjectMember | null>(null);

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!id || Number.isNaN(id)) {
      this.errorMessage.set('Invalid project ID.');
      this.loading.set(false);
      return;
    }

    this.loadProject(id);
  }

  protected loadProject(id: number): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.projectService
      .getProjectById(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => {
          this.project.set(detail);
          this.loading.set(false);

          if (detail.canManage && this.activeUsers().length === 0) {
            this.loadActiveUsers();
          }
        },
        error: (err: Error) => {
          this.errorMessage.set(err.message);
          this.loading.set(false);
        }
      });
  }

  protected onAddMember(): void {
    const proj = this.project();
    const userId = Number(this.selectedUserId);
    if (!proj || !userId || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.projectService
      .addMember(proj.id, userId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (added) => {
          this.busy.set(false);
          this.selectedUserId = 0;
          this.successMessage.set(`Added ${added.fullName} to the project.`);
          this.loadProject(proj.id);
        },
        error: (err: Error) => {
          this.busy.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }

  protected confirmRemoveMember(): void {
    const proj = this.project();
    const member = this.memberToRemove();
    if (!proj || !member || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.projectService
      .removeMember(proj.id, member.userId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.memberToRemove.set(null);
          this.successMessage.set(`Removed ${member.fullName} from the project.`);
          this.loadProject(proj.id);
        },
        error: (err: Error) => {
          this.busy.set(false);
          this.memberToRemove.set(null);
          this.errorMessage.set(err.message);
        }
      });
  }

  protected confirmDelete(): void {
    const proj = this.project();
    if (!proj || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);

    this.projectService
      .deleteProject(proj.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.confirmDeleteProject.set(false);
          void this.router.navigate(['/projects']);
        },
        error: (err: Error) => {
          this.busy.set(false);
          this.confirmDeleteProject.set(false);
          this.errorMessage.set(err.message);
        }
      });
  }

  protected statusLabel(status: ProjectStatus): string {
    return status === 'OnHold' ? 'On Hold' : status;
  }

  protected statusTone(status: ProjectStatus): BadgeTone {
    switch (status) {
      case 'Active':
        return 'success';
      case 'Completed':
        return 'primary';
      case 'OnHold':
        return 'warning';
      default:
        return 'secondary';
    }
  }

  private loadActiveUsers(): void {
    this.userService
      .getUsers('', 1, 100)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.activeUsers.set(result.items);
        },
        error: () => {
          // Non-fatal if user selector cannot load
        }
      });
  }
}
