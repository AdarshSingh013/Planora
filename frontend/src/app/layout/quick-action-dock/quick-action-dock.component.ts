import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { CommandCenterService } from '../../core/services/command-center.service';
import { TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';

@Component({
  selector: 'app-quick-action-dock',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, TfIconComponent],
  template: `
    <nav class="tf-quick-dock shadow-lg d-none d-sm-flex align-items-center gap-1 px-2 py-1" aria-label="Quick action dock">
      <a
        routerLink="/dashboard"
        routerLinkActive="tf-dock-active"
        [routerLinkActiveOptions]="{ exact: true }"
        class="tf-dock-btn"
        title="Dashboard Overview"
        aria-label="Dashboard Overview">
        <app-tf-icon name="layout-dashboard" [size]="17" />
        <span class="tf-dock-label d-none d-md-inline">Home</span>
      </a>

      <a
        routerLink="/board"
        routerLinkActive="tf-dock-active"
        class="tf-dock-btn"
        title="Kanban Board"
        aria-label="Kanban Board">
        <app-tf-icon name="columns-3" [size]="17" />
        <span class="tf-dock-label d-none d-md-inline">Board</span>
      </a>

      @if (canCreate()) {
        <a
          routerLink="/projects/new"
          routerLinkActive="tf-dock-active"
          class="tf-dock-btn"
          title="Create New Project"
          aria-label="Create New Project">
          <app-tf-icon name="folder-kanban" [size]="17" />
          <span class="tf-dock-label d-none d-md-inline">New Project</span>
        </a>

        <a
          routerLink="/tasks/new"
          routerLinkActive="tf-dock-active"
          class="tf-dock-btn tf-dock-accent"
          title="Create New Task"
          aria-label="Create New Task">
          <app-tf-icon name="plus" [size]="17" />
          <span class="tf-dock-label d-none d-md-inline">New Task</span>
        </a>
      }

      <div class="tf-dock-sep mx-1"></div>

      <button
        type="button"
        class="tf-dock-btn"
        title="Open Command Bar (Ctrl+K)"
        aria-label="Open Command Bar"
        (click)="openCommandBar()">
        <app-tf-icon name="command" [size]="16" />
        <span class="tf-kbd ms-1 d-none d-md-inline">Ctrl K</span>
      </button>
    </nav>
  `,
  styles: `
    .tf-quick-dock {
      position: fixed;
      bottom: 1rem;
      left: 50%;
      transform: translateX(-50%);
      z-index: 1025;
      background-color: rgba(255, 255, 255, 0.9);
      backdrop-filter: blur(14px);
      border: 1px solid rgba(226, 232, 240, 0.95);
      border-radius: 999px;
      box-shadow:
        0 10px 30px -6px rgba(15, 23, 42, 0.12),
        0 2px 6px rgba(15, 23, 42, 0.05);
    }

    .tf-dock-btn {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
      padding: 0.45rem 0.78rem;
      border-radius: 999px;
      border: 0;
      background: transparent;
      color: var(--tf-text-secondary);
      text-decoration: none;
      font-size: 0.78rem;
      font-weight: 500;
      white-space: nowrap;
      transition: background-color 0.16s ease, color 0.16s ease, transform 0.16s cubic-bezier(0.16, 1, 0.3, 1);
    }

    .tf-dock-btn:hover,
    .tf-dock-btn:focus-visible {
      background-color: #f1f5f9;
      color: var(--tf-text-primary);
      transform: translateY(-2px);
      outline: none;
    }

    .tf-dock-active {
      background-color: rgba(79, 70, 229, 0.12);
      color: #4338ca !important;
      font-weight: 600;
    }

    .tf-dock-accent {
      background-color: var(--tf-accent-primary);
      color: #ffffff !important;
    }

    .tf-dock-accent:hover {
      background-color: var(--tf-accent-primary-hover);
      color: #ffffff !important;
    }

    .tf-dock-sep {
      width: 1px;
      height: 1.25rem;
      background-color: var(--tf-border);
    }
  `
})
export class QuickActionDockComponent {
  private readonly authService = inject(AuthService);
  private readonly commandCenter = inject(CommandCenterService);

  protected readonly canCreate = computed(() => {
    const role = this.authService.currentUser()?.role;
    return role === 'Admin' || role === 'ProjectManager';
  });

  protected openCommandBar(): void {
    this.commandCenter.open();
  }
}
