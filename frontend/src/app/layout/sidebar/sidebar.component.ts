import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { UserRole } from '../../core/models/auth.models';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { LucideIconName, TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';

interface SideNavItem {
  label: string;
  route: string;
  icon: LucideIconName;
  roles?: readonly UserRole[];
  exact?: boolean;
}

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, TfIconComponent],
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss'
})
export class SidebarComponent {
  private readonly authService = inject(AuthService);
  protected readonly themeService = inject(ThemeService);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly collapsed = this.themeService.sidebarCollapsed;
  protected readonly mobileOpen = this.themeService.mobileSidebarOpen;

  private readonly allNavItems: readonly SideNavItem[] = [
    { label: 'Dashboard', route: '/dashboard', icon: 'layout-dashboard', exact: true },
    { label: 'Projects', route: '/projects', icon: 'folder-kanban' },
    { label: 'Tasks', route: '/tasks', icon: 'check-square' },
    { label: 'Kanban Board', route: '/board', icon: 'columns-3' },
    { label: 'Users', route: '/users', icon: 'users', roles: ['Admin'] },
    { label: 'Profile & Security', route: '/profile', icon: 'user' }
  ];

  protected readonly navItems = computed(() => {
    const role = this.currentUser()?.role;
    return this.allNavItems.filter(
      (item) => !item.roles || (role !== undefined && item.roles.includes(role))
    );
  });

  protected readonly roleLabel = computed(() => {
    const role = this.currentUser()?.role;
    switch (role) {
      case 'ProjectManager':
        return 'Project Manager';
      case 'TeamMember':
        return 'Team Member';
      default:
        return role ?? 'Member';
    }
  });

  protected readonly initials = computed(() => {
    const name = this.currentUser()?.fullName?.trim();
    if (!name) {
      return 'TF';
    }
    const parts = name.split(/\s+/).filter(Boolean);
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
  });

  protected toggleCollapse(): void {
    this.themeService.toggleSidebar();
  }

  protected closeMobile(): void {
    this.themeService.closeMobileSidebar();
  }
}
