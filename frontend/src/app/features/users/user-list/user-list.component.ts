import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { UserRole } from '../../../core/models/auth.models';
import { UserListItem } from '../../../core/models/user.models';
import { AuthService } from '../../../core/services/auth.service';
import { UserService } from '../../../core/services/user.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { PaginationComponent } from '../../../shared/components/pagination/pagination.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TfIconComponent } from '../../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../../shared/directives/spotlight-tilt.directive';

interface PendingAction {
  type: 'role' | 'status';
  user: UserListItem;
  newRole?: UserRole;
  newActive?: boolean;
  title: string;
  message: string;
  confirmLabel: string;
  tone: 'primary' | 'danger';
}

@Component({
  selector: 'app-user-list',
  standalone: true,
  imports: [DatePipe, FormsModule, ConfirmDialogComponent, PaginationComponent, StatusBadgeComponent, TfIconComponent, SpotlightTiltDirective],
  templateUrl: './user-list.component.html',
  styleUrl: './user-list.component.scss'
})
export class UserListComponent implements OnInit {
  private readonly userService = inject(UserService);
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentUserId = () => this.authService.currentUser()?.id ?? null;
  protected readonly availableRoles: readonly UserRole[] = ['Admin', 'ProjectManager', 'TeamMember'];

  protected readonly users = signal<UserListItem[]>([]);
  protected readonly page = signal(1);
  protected readonly pageSize = 10;
  protected readonly totalCount = signal(0);
  protected searchTerm = '';

  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly pendingAction = signal<PendingAction | null>(null);

  ngOnInit(): void {
    this.loadUsers();
  }

  protected loadUsers(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.userService
      .getUsers(this.searchTerm, this.page(), this.pageSize)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.users.set(result.items);
          this.totalCount.set(result.totalCount);
          this.loading.set(false);
        },
        error: (err: Error) => {
          this.errorMessage.set(err.message);
          this.loading.set(false);
        }
      });
  }

  protected onSearch(): void {
    this.page.set(1);
    this.loadUsers();
  }

  protected onClearSearch(): void {
    this.searchTerm = '';
    this.page.set(1);
    this.loadUsers();
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
    this.loadUsers();
  }

  protected requestRoleChange(user: UserListItem, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const newRole = select.value as UserRole;

    if (!newRole || newRole === user.role) {
      return;
    }

    // Revert visually until confirmed
    select.value = user.role ?? 'TeamMember';

    this.pendingAction.set({
      type: 'role',
      user,
      newRole,
      title: 'Confirm Role Change',
      message: `Change ${user.fullName}'s role from ${this.formatRole(user.role)} to ${this.formatRole(newRole)}?`,
      confirmLabel: 'Update Role',
      tone: 'primary'
    });
  }

  protected requestStatusToggle(user: UserListItem): void {
    const nextActive = !(user.isActive ?? true);
    this.pendingAction.set({
      type: 'status',
      user,
      newActive: nextActive,
      title: nextActive ? 'Activate User Account' : 'Deactivate User Account',
      message: nextActive
        ? `Restore TaskFlow access for ${user.fullName}?`
        : `Deactivate ${user.fullName}? Active sessions will be blocked immediately.`,
      confirmLabel: nextActive ? 'Activate' : 'Deactivate',
      tone: nextActive ? 'primary' : 'danger'
    });
  }

  protected confirmPendingAction(): void {
    const action = this.pendingAction();
    if (!action || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    if (action.type === 'role' && action.newRole) {
      this.userService
        .updateRole(action.user.id, action.newRole)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (updated) => {
            this.busy.set(false);
            this.pendingAction.set(null);
            this.successMessage.set(`Updated ${updated.fullName}'s role to ${this.formatRole(updated.role)}.`);
            this.loadUsers();
          },
          error: (err: Error) => {
            this.busy.set(false);
            this.pendingAction.set(null);
            this.errorMessage.set(err.message);
          }
        });
      return;
    }

    if (action.type === 'status' && action.newActive !== undefined) {
      this.userService
        .updateStatus(action.user.id, action.newActive)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (updated) => {
            this.busy.set(false);
            this.pendingAction.set(null);
            this.successMessage.set(
              `${updated.fullName} is now ${updated.isActive ? 'active' : 'deactivated'}.`
            );
            this.loadUsers();
          },
          error: (err: Error) => {
            this.busy.set(false);
            this.pendingAction.set(null);
            this.errorMessage.set(err.message);
          }
        });
    }
  }

  protected cancelPendingAction(): void {
    if (!this.busy()) {
      this.pendingAction.set(null);
    }
  }

  protected formatRole(role?: UserRole): string {
    switch (role) {
      case 'ProjectManager':
        return 'Project Manager';
      case 'TeamMember':
        return 'Team Member';
      default:
        return role ?? 'Member';
    }
  }
}
