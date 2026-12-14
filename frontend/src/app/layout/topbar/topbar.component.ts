import { DatePipe } from '@angular/common';
import {
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { NotificationItem } from '../../core/models/notification.models';
import { AuthService } from '../../core/services/auth.service';
import { CommandCenterService } from '../../core/services/command-center.service';
import { NotificationService } from '../../core/services/notification.service';
import { ThemeService } from '../../core/services/theme.service';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { LucideIconName, TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';

@Component({
  selector: 'app-topbar',
  standalone: true,
  imports: [DatePipe, StatusBadgeComponent, TfIconComponent],
  templateUrl: './topbar.component.html',
  styleUrl: './topbar.component.scss'
})
export class TopbarComponent implements OnInit, OnDestroy {
  private readonly authService = inject(AuthService);
  private readonly notificationService = inject(NotificationService);
  private readonly commandCenter = inject(CommandCenterService);
  protected readonly themeService = inject(ThemeService);
  private readonly router = inject(Router);
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly isDark = this.themeService.isDark;

  protected readonly notifications = this.notificationService.notifications;
  protected readonly unreadCount = this.notificationService.unreadCount;
  protected readonly notificationsLoading = this.notificationService.loading;
  protected readonly notificationsError = this.notificationService.error;
  protected readonly panelOpen = signal(false);
  protected readonly currentUrl = signal(this.router.url);

  protected readonly pageTitle = computed(() => {
    const url = this.currentUrl().split('?')[0];
    if (url.startsWith('/projects/new')) return 'Create Project';
    if (url.includes('/board') || url.startsWith('/board')) return 'Kanban Board';
    if (url.startsWith('/projects')) return 'Projects';
    if (url.startsWith('/tasks/new')) return 'Create Task';
    if (url.startsWith('/tasks')) return 'Tasks';
    if (url.startsWith('/users')) return 'User Administration';
    if (url.startsWith('/profile')) return 'Profile & Security';
    return 'Dashboard';
  });

  protected readonly unreadBadgeText = computed(() => {
    const count = this.unreadCount();
    return count > 99 ? '99+' : String(count);
  });

  ngOnInit(): void {
    if (this.authService.isAuthenticated()) {
      this.notificationService.startPolling();
    }

    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((event) => {
        this.currentUrl.set(event.urlAfterRedirects);
      });
  }

  ngOnDestroy(): void {
    this.notificationService.stopPolling();
    this.notificationService.reset();
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    if (this.panelOpen()) {
      this.panelOpen.set(false);
    }
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: MouseEvent): void {
    const target = event.target as Node | null;
    if (target && !this.elementRef.nativeElement.contains(target)) {
      this.panelOpen.set(false);
    }
  }

  protected openCommandBar(): void {
    this.panelOpen.set(false);
    this.commandCenter.open();
  }

  protected toggleMobileSidebar(): void {
    this.panelOpen.set(false);
    this.themeService.toggleMobileSidebar();
  }

  protected toggleNotificationsPanel(): void {
    const nextOpen = !this.panelOpen();
    this.panelOpen.set(nextOpen);

    if (
      nextOpen &&
      this.notifications().length === 0 &&
      !this.notificationsLoading() &&
      !this.notificationsError()
    ) {
      this.refreshNotifications();
    }
  }

  protected refreshNotifications(): void {
    this.notificationService
      .fetchNotifications()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        error: () => {
          // Error state handled in NotificationService.
        }
      });
  }

  protected onMarkAsRead(item: NotificationItem, event?: Event): void {
    event?.stopPropagation();
    if (item.isRead || this.isMarking(item.id)) {
      return;
    }

    this.notificationService
      .markAsRead(item.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        error: () => {
          // Error state handled in NotificationService.
        }
      });
  }

  protected onOpenNotification(item: NotificationItem): void {
    if (!item.isRead && !this.isMarking(item.id)) {
      this.notificationService
        .markAsRead(item.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          error: () => {
            // Preserve navigation on transient failures.
          }
        });
    }

    this.panelOpen.set(false);
    if (item.taskId) {
      void this.router.navigate(['/tasks', item.taskId]);
    }
  }

  protected isMarking(notificationId: number): boolean {
    return this.notificationService.isMarking(notificationId);
  }

  protected formatTypeLabel(type: string): string {
    switch (type) {
      case 'TaskAssigned':
        return 'Assigned';
      case 'TaskStatusChanged':
        return 'Status';
      case 'CommentAdded':
        return 'Comment';
      case 'DeadlineReminder':
        return 'Deadline';
      default:
        return type;
    }
  }

  protected getTypeIcon(type: string): LucideIconName {
    switch (type) {
      case 'TaskAssigned':
        return 'user-plus';
      case 'TaskStatusChanged':
        return 'columns-3';
      case 'CommentAdded':
        return 'message-square';
      case 'DeadlineReminder':
        return 'clock';
      default:
        return 'bell';
    }
  }

  protected onLogout(): void {
    this.notificationService.stopPolling();
    this.notificationService.reset();
    this.authService.logout();
  }
}
