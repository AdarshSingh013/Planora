import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ProjectStatus, ProjectSummary } from '../../../core/models/project.models';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectService } from '../../../core/services/project.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { BadgeTone, StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../../shared/directives/spotlight-tilt.directive';

@Component({
  selector: 'app-projects-list',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    ConfirmDialogComponent,
    PaginationComponent,
    StatusBadgeComponent,
    TfIconComponent,
    SpotlightTiltDirective
  ],
  templateUrl: './projects-list.component.html',
  styleUrl: './projects-list.component.scss'
})
export class ProjectsListComponent implements OnInit {
  private readonly projectService = inject(ProjectService);
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly canCreate = computed(() => {
    const role = this.currentUser()?.role;
    return role === 'Admin' || role === 'ProjectManager';
  });

  protected readonly statuses: readonly ProjectStatus[] = ['Planning', 'Active', 'Completed', 'OnHold'];

  protected readonly projects = signal<ProjectSummary[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = 10;
  protected readonly totalCount = signal(0);
  protected searchTerm = '';
  protected statusFilter = '';

  protected readonly loading = signal(true);
  protected readonly deleting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly projectToDelete = signal<ProjectSummary | null>(null);

  ngOnInit(): void {
    this.loadProjects();
  }

  protected loadProjects(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.projectService
      .getProjects(this.searchTerm, this.statusFilter, this.page(), this.pageSize)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.projects.set(result.items);
          this.totalCount.set(result.totalCount);
          this.loading.set(false);
        },
        error: (err: Error) => {
          this.errorMessage.set(err.message);
          this.loading.set(false);
        }
      });
  }

  protected onFilter(): void {
    this.page.set(1);
    this.loadProjects();
  }

  protected onClearFilters(): void {
    this.searchTerm = '';
    this.statusFilter = '';
    this.page.set(1);
    this.loadProjects();
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.loadProjects();
  }

  protected canManage(project: ProjectSummary): boolean {
    const user = this.currentUser();
    if (!user) {
      return false;
    }

    return user.role === 'Admin' || (user.role === 'ProjectManager' && project.managerId === user.id);
  }

  protected requestDelete(project: ProjectSummary): void {
    this.projectToDelete.set(project);
  }

  protected confirmDelete(): void {
    const target = this.projectToDelete();
    if (!target || this.deleting()) {
      return;
    }

    this.deleting.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.projectService
      .deleteProject(target.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.deleting.set(false);
          this.projectToDelete.set(null);
          this.successMessage.set(`Project "${target.projectName}" was deleted.`);
          this.loadProjects();
        },
        error: (err: Error) => {
          this.deleting.set(false);
          this.projectToDelete.set(null);
          this.errorMessage.set(err.message);
        }
      });
  }

  protected cancelDelete(): void {
    if (!this.deleting()) {
      this.projectToDelete.set(null);
    }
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
}
