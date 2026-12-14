import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { CommandCenterService } from '../../core/services/command-center.service';
import { TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';

@Component({
  selector: 'app-dynamic-island',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, TfIconComponent],
  template: `
    <div class="tf-island-anchor d-flex justify-content-center" role="region" aria-label="Dynamic Island quick controls">
      <nav
        class="tf-dynamic-island d-flex align-items-center"
        [class.tf-island-expanded]="expanded()"
        (mouseenter)="expanded.set(true)"
        (mouseleave)="expanded.set(false)"
        (focusin)="expanded.set(true)"
        (focusout)="expanded.set(false)">
        <span class="tf-island-pulse" title="Workspace Active" aria-hidden="true"></span>

        <a
          routerLink="/dashboard"
          routerLinkActive="tf-island-active"
          [routerLinkActiveOptions]="{ exact: true }"
          class="tf-island-btn"
          title="Dashboard"
          aria-label="Dashboard">
          <app-tf-icon name="layout-dashboard" [size]="15" />
          <span class="tf-island-label d-none d-sm-inline">Home</span>
        </a>

        <a
          routerLink="/board"
          routerLinkActive="tf-island-active"
          class="tf-island-btn"
          title="Kanban Board"
          aria-label="Kanban Board">
          <app-tf-icon name="columns-3" [size]="15" />
          <span class="tf-island-label d-none d-sm-inline">Board</span>
        </a>

        @if (canCreate()) {
          <a
            routerLink="/projects/new"
            routerLinkActive="tf-island-active"
            class="tf-island-btn"
            title="New Project"
            aria-label="New Project">
            <app-tf-icon name="folder-kanban" [size]="15" />
            <span class="tf-island-label d-none d-md-inline">Project</span>
          </a>

          <a
            routerLink="/tasks/new"
            routerLinkActive="tf-island-active"
            class="tf-island-btn tf-island-primary"
            title="New Task"
            aria-label="New Task">
            <app-tf-icon name="plus" [size]="15" />
            <span class="tf-island-label d-none d-sm-inline">New Task</span>
          </a>
        }

        <span class="tf-island-divider"></span>

        <button
          type="button"
          class="tf-island-btn tf-island-cmd"
          title="Open Command Search (Ctrl+K)"
          aria-label="Open command search"
          (click)="openCommandBar()">
          <app-tf-icon name="command" [size]="14" />
          <span class="tf-island-kbd">K</span>
        </button>
      </nav>
    </div>
  `,
  styles: `
    .tf-island-anchor {
      position: fixed;
      bottom: max(0.75rem, env(safe-area-inset-bottom));
      left: 50%;
      transform: translateX(-50%);
      z-index: 1040;
      width: max-content;
      max-width: calc(100vw - 1.25rem);
      pointer-events: none;
    }

    .tf-dynamic-island {
      pointer-events: auto;
      gap: 0.25rem;
      padding: 0.36rem 0.55rem;
      border-radius: 999px;
      background: rgba(9, 9, 11, 0.88);
      backdrop-filter: blur(26px) saturate(180%);
      -webkit-backdrop-filter: blur(26px) saturate(180%);
      border: 1px solid rgba(255, 255, 255, 0.14);
      box-shadow:
        0 20px 44px -10px rgba(0, 0, 0, 0.45),
        inset 0 1px 0 rgba(255, 255, 255, 0.14);
      max-width: 100%;
      overflow-x: auto;
      transition:
        transform 280ms cubic-bezier(0.22, 1, 0.36, 1),
        padding 280ms cubic-bezier(0.22, 1, 0.36, 1),
        box-shadow 280ms ease;
    }

    .tf-dynamic-island.tf-island-expanded {
      transform: scale(1.03) translateY(-2px);
      padding: 0.42rem 0.72rem;
      box-shadow:
        0 26px 56px -12px rgba(0, 0, 0, 0.55),
        inset 0 1px 0 rgba(255, 255, 255, 0.2);
    }

    .tf-island-pulse {
      width: 7px;
      height: 7px;
      margin: 0 0.3rem 0 0.2rem;
      border-radius: 50%;
      background-color: #10b981;
      box-shadow: 0 0 8px rgba(16, 185, 129, 0.8);
      flex-shrink: 0;
    }

    .tf-island-btn {
      display: inline-flex;
      align-items: center;
      gap: 0.35rem;
      padding: 0.38rem 0.62rem;
      border-radius: 999px;
      border: 0;
      background: transparent;
      color: #d4d4d8;
      text-decoration: none;
      font-size: 0.76rem;
      font-weight: 500;
      white-space: nowrap;
      flex-shrink: 0;
      transition: background-color 0.16s ease, color 0.16s ease, transform 0.16s ease;

      &:hover,
      &:focus-visible {
        background-color: rgba(255, 255, 255, 0.12);
        color: #ffffff;
        outline: none;
      }
    }

    .tf-island-active {
      background-color: rgba(255, 255, 255, 0.16);
      color: #ffffff;
      font-weight: 600;
    }

    .tf-island-primary {
      background-color: #ffffff;
      color: #09090b !important;
      font-weight: 600;

      &:hover,
      &:focus-visible {
        background-color: #e4e4e7;
        color: #09090b !important;
      }
    }

    .tf-island-divider {
      width: 1px;
      height: 1rem;
      background-color: rgba(255, 255, 255, 0.16);
      margin: 0 0.15rem;
      flex-shrink: 0;
    }

    .tf-island-kbd {
      font-family: var(--tf-font-mono);
      font-size: 0.68rem;
      font-weight: 600;
      opacity: 0.85;
    }
  `
})
export class DynamicIslandComponent {
  private readonly authService = inject(AuthService);
  private readonly commandCenter = inject(CommandCenterService);

  protected readonly expanded = signal(false);

  protected readonly canCreate = computed(() => {
    const role = this.authService.currentUser()?.role;
    return role === 'Admin' || role === 'ProjectManager';
  });

  protected openCommandBar(): void {
    this.commandCenter.open();
  }
}
