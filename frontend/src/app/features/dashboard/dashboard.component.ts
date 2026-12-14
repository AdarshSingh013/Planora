import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ChartConfiguration, ChartData } from 'chart.js';
import { BaseChartDirective, provideCharts, withDefaultRegisterables } from 'ng2-charts';
import { catchError, forkJoin, of } from 'rxjs';
import {
  DashboardSummary,
  ProjectProgressItem,
  RecentActivityItem,
  TaskStatistics
} from '../../core/models/dashboard.models';
import { AuthService } from '../../core/services/auth.service';
import { DashboardService } from '../../core/services/dashboard.service';
import { ThemeService } from '../../core/services/theme.service';
import { BadgeTone, StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { LucideIconName, TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../shared/directives/spotlight-tilt.directive';

interface SummaryCardVm {
  key: keyof DashboardSummary;
  title: string;
  subtitle: string;
  icon: LucideIconName;
  dotTone?: 'success' | 'danger' | 'warning';
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    DatePipe,
    RouterLink,
    BaseChartDirective,
    StatusBadgeComponent,
    TfIconComponent,
    SpotlightTiltDirective
  ],
  providers: [provideCharts(withDefaultRegisterables())],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit {
  private readonly dashboardService = inject(DashboardService);
  private readonly authService = inject(AuthService);
  private readonly themeService = inject(ThemeService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly isDark = this.themeService.isDark;

  protected readonly loadingSummary = signal(true);
  protected readonly loadingProgress = signal(true);
  protected readonly loadingStats = signal(true);
  protected readonly loadingActivity = signal(true);

  protected readonly summaryError = signal<string | null>(null);
  protected readonly progressError = signal<string | null>(null);
  protected readonly statsError = signal<string | null>(null);
  protected readonly activityError = signal<string | null>(null);

  protected readonly summary = signal<DashboardSummary | null>(null);
  protected readonly projectProgress = signal<ProjectProgressItem[]>([]);
  protected readonly taskStatistics = signal<TaskStatistics | null>(null);
  protected readonly recentActivity = signal<RecentActivityItem[]>([]);

  protected readonly isRefreshing = computed(
    () =>
      this.loadingSummary() ||
      this.loadingProgress() ||
      this.loadingStats() ||
      this.loadingActivity()
  );

  protected readonly hasStatusTasks = computed(() => {
    const stats = this.taskStatistics();
    return !!stats && stats.byStatus.some((bucket) => bucket.count > 0);
  });

  protected readonly hasPriorityTasks = computed(() => {
    const stats = this.taskStatistics();
    return !!stats && stats.byPriority.some((bucket) => bucket.count > 0);
  });

  protected readonly summaryCards: readonly SummaryCardVm[] = [
    {
      key: 'totalProjects',
      title: 'Total Projects',
      subtitle: 'Accessible workspaces',
      icon: 'folder-kanban'
    },
    {
      key: 'activeProjects',
      title: 'Active Projects',
      subtitle: 'Currently in progress',
      icon: 'zap'
    },
    {
      key: 'totalTasks',
      title: 'Total Tasks',
      subtitle: 'Across visible projects',
      icon: 'list-todo'
    },
    {
      key: 'completedTasks',
      title: 'Completed Tasks',
      subtitle: 'Finished work items',
      icon: 'check-circle-2',
      dotTone: 'success'
    },
    {
      key: 'pendingTasks',
      title: 'Pending Tasks',
      subtitle: 'Remaining to complete',
      icon: 'hourglass',
      dotTone: 'warning'
    },
    {
      key: 'overdueTasks',
      title: 'Overdue Tasks',
      subtitle: 'Past UTC due date',
      icon: 'alert-circle',
      dotTone: 'danger'
    }
  ];

  protected readonly statusChartData = computed<ChartData<'doughnut'>>(() => {
    const buckets = this.taskStatistics()?.byStatus ?? [];
    const dark = this.isDark();
    return {
      labels: buckets.map((b) => b.label),
      datasets: [
        {
          data: buckets.map((b) => b.count),
          backgroundColor: dark
            ? ['#52525b', '#fafafa', '#a1a1aa', '#10b981']
            : ['#d4d4d8', '#09090b', '#71717a', '#10b981'],
          hoverOffset: 5,
          borderWidth: 3,
          borderColor: dark ? '#111114' : '#ffffff'
        }
      ]
    };
  });

  protected readonly statusChartOptions = computed<ChartConfiguration<'doughnut'>['options']>(() => {
    const dark = this.isDark();
    return {
      responsive: true,
      maintainAspectRatio: false,
      cutout: '70%',
      plugins: {
        legend: {
          position: 'bottom',
          labels: {
            color: dark ? '#a1a1aa' : '#52525b',
            usePointStyle: true,
            padding: 16
          }
        }
      }
    };
  });

  protected readonly priorityChartData = computed<ChartData<'bar'>>(() => {
    const buckets = this.taskStatistics()?.byPriority ?? [];
    const dark = this.isDark();
    return {
      labels: buckets.map((b) => b.label),
      datasets: [
        {
          label: 'Tasks',
          data: buckets.map((b) => b.count),
          backgroundColor: dark
            ? ['#52525b', '#a1a1aa', '#e4e4e7', '#ef4444']
            : ['#d4d4d8', '#71717a', '#18181b', '#ef4444'],
          borderRadius: 8,
          maxBarThickness: 38
        }
      ]
    };
  });

  protected readonly priorityChartOptions = computed<ChartConfiguration<'bar'>['options']>(() => {
    const dark = this.isDark();
    return {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: {
          display: false
        }
      },
      scales: {
        y: {
          beginAtZero: true,
          ticks: {
            color: dark ? '#a1a1aa' : '#71717a',
            precision: 0
          },
          grid: {
            color: dark ? 'rgba(255, 255, 255, 0.08)' : 'rgba(9, 9, 11, 0.06)'
          },
          border: {
            display: false
          }
        },
        x: {
          ticks: {
            color: dark ? '#a1a1aa' : '#71717a'
          },
          grid: {
            display: false
          },
          border: {
            display: false
          }
        }
      }
    };
  });

  ngOnInit(): void {
    this.loadDashboard();
  }

  protected loadDashboard(): void {
    this.loadingSummary.set(true);
    this.loadingProgress.set(true);
    this.loadingStats.set(true);
    this.loadingActivity.set(true);

    this.summaryError.set(null);
    this.progressError.set(null);
    this.statsError.set(null);
    this.activityError.set(null);

    forkJoin({
      summary: this.dashboardService.getSummary().pipe(
        catchError((err: Error) => {
          this.summaryError.set(err.message);
          return of(null);
        })
      ),
      progress: this.dashboardService.getProjectProgress().pipe(
        catchError((err: Error) => {
          this.progressError.set(err.message);
          return of(null);
        })
      ),
      statistics: this.dashboardService.getTaskStatistics().pipe(
        catchError((err: Error) => {
          this.statsError.set(err.message);
          return of(null);
        })
      ),
      activity: this.dashboardService.getRecentActivity(10).pipe(
        catchError((err: Error) => {
          this.activityError.set(err.message);
          return of(null);
        })
      )
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(({ summary, progress, statistics, activity }) => {
        if (summary !== null) {
          this.summary.set(summary);
        }
        if (progress !== null) {
          this.projectProgress.set(progress);
        }
        if (statistics !== null) {
          this.taskStatistics.set(statistics);
        }
        if (activity !== null) {
          this.recentActivity.set(activity);
        }

        this.loadingSummary.set(false);
        this.loadingProgress.set(false);
        this.loadingStats.set(false);
        this.loadingActivity.set(false);
      });
  }

  protected formatRoleLabel(role?: string | null): string {
    switch (role) {
      case 'ProjectManager':
        return 'Project Manager';
      case 'TeamMember':
        return 'Team Member';
      case 'Admin':
        return 'Admin';
      default:
        return role ?? 'Member';
    }
  }

  protected formatActionLabel(action: string): string {
    switch (action) {
      case 'ProjectCreated':
        return 'Project Created';
      case 'ProjectUpdated':
        return 'Project Updated';
      case 'MemberAdded':
        return 'Member Added';
      case 'MemberRemoved':
        return 'Member Removed';
      case 'TaskCreated':
        return 'Task Created';
      case 'TaskUpdated':
        return 'Task Updated';
      case 'TaskStatusChanged':
        return 'Status Changed';
      case 'TaskAssigned':
        return 'Task Assigned';
      case 'TaskDeleted':
        return 'Task Deleted';
      case 'CommentAdded':
        return 'Comment';
      default:
        return action;
    }
  }

  protected getActionTone(action: string): BadgeTone {
    switch (action) {
      case 'ProjectCreated':
      case 'TaskCreated':
      case 'TaskStatusChanged':
        return 'primary';
      case 'TaskAssigned':
      case 'MemberAdded':
        return 'success';
      case 'TaskUpdated':
      case 'ProjectUpdated':
        return 'warning';
      case 'TaskDeleted':
      case 'MemberRemoved':
        return 'danger';
      default:
        return 'secondary';
    }
  }
}
