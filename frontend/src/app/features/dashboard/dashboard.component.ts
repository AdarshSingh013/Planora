import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ChartConfiguration, ChartData } from 'chart.js';
import { BaseChartDirective, provideCharts, withDefaultRegisterables } from 'ng2-charts';
import { catchError, forkJoin, of } from 'rxjs';
import { UserRole } from '../../core/models/auth.models';
import {
  DashboardSummary,
  ProjectProgressItem,
  RecentActivityItem,
  TaskStatistics
} from '../../core/models/dashboard.models';
import { AuthService } from '../../core/services/auth.service';
import { CommandCenterService } from '../../core/services/command-center.service';
import { DashboardService } from '../../core/services/dashboard.service';
import { BadgeTone, StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { LucideIconName, TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../shared/directives/spotlight-tilt.directive';

interface SummaryCardVm {
  key: keyof DashboardSummary;
  title: string;
  subtitle: string;
  icon: LucideIconName;
  iconTone: 'primary' | 'info' | 'success' | 'warning' | 'danger' | 'secondary';
}

interface WorkspaceModuleCard {
  id: string;
  name: string;
  description: string;
  route: string;
  icon: LucideIconName;
  accent: 'primary' | 'cyan' | 'success' | 'warning' | 'secondary';
  roles?: readonly UserRole[];
  metricLabel: string;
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
  private readonly commandCenter = inject(CommandCenterService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currentUser = this.authService.currentUser;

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

  protected readonly workspaceModules = computed<WorkspaceModuleCard[]>(() => {
    const user = this.currentUser();
    const role = user?.role;
    const sum = this.summary();

    const modules: WorkspaceModuleCard[] = [
      {
        id: 'projects',
        name: 'Projects',
        description: 'Manage project timelines, ownership, and team memberships.',
        route: '/projects',
        icon: 'folder-kanban',
        accent: 'primary',
        metricLabel: sum ? `${sum.activeProjects} active · ${sum.totalProjects} total` : 'Accessible workspaces'
      },
      {
        id: 'tasks',
        name: 'Tasks',
        description: 'Search, filter, assign, and update project deliverables.',
        route: '/tasks',
        icon: 'check-square',
        accent: 'cyan',
        metricLabel: sum ? `${sum.pendingTasks} pending · ${sum.overdueTasks} overdue` : 'Actionable work'
      },
      {
        id: 'board',
        name: 'Kanban Board',
        description: 'Move workflow cards across To Do, In Progress, Review, and Done.',
        route: '/board',
        icon: 'columns-3',
        accent: 'success',
        metricLabel: sum ? `${sum.completedTasks} / ${sum.totalTasks} completed` : '4 workflow columns'
      },
      {
        id: 'users',
        name: 'Team & Users',
        description: 'Administer workspace roles and account activation status.',
        route: '/users',
        icon: 'users',
        accent: 'warning',
        roles: ['Admin'],
        metricLabel: 'Admin directory'
      },
      {
        id: 'profile',
        name: 'Profile & Security',
        description: 'Update display details and rotate your account password.',
        route: '/profile',
        icon: 'user',
        accent: 'secondary',
        metricLabel: this.formatRoleLabel(role)
      }
    ];

    return modules.filter(
      (mod) => !mod.roles || (role !== undefined && mod.roles.includes(role))
    );
  });

  protected readonly summaryCards: readonly SummaryCardVm[] = [
    {
      key: 'totalProjects',
      title: 'Total Projects',
      subtitle: 'Accessible workspaces',
      icon: 'folder-kanban',
      iconTone: 'primary'
    },
    {
      key: 'activeProjects',
      title: 'Active Projects',
      subtitle: 'Currently in progress',
      icon: 'zap',
      iconTone: 'info'
    },
    {
      key: 'totalTasks',
      title: 'Total Tasks',
      subtitle: 'Across visible projects',
      icon: 'list-todo',
      iconTone: 'secondary'
    },
    {
      key: 'completedTasks',
      title: 'Completed Tasks',
      subtitle: 'Finished work items',
      icon: 'check-circle-2',
      iconTone: 'success'
    },
    {
      key: 'pendingTasks',
      title: 'Pending Tasks',
      subtitle: 'Remaining to complete',
      icon: 'hourglass',
      iconTone: 'warning'
    },
    {
      key: 'overdueTasks',
      title: 'Overdue Tasks',
      subtitle: 'Past UTC due date',
      icon: 'alert-circle',
      iconTone: 'danger'
    }
  ];

  protected readonly statusChartData = computed<ChartData<'doughnut'>>(() => {
    const buckets = this.taskStatistics()?.byStatus ?? [];
    return {
      labels: buckets.map((b) => b.label),
      datasets: [
        {
          data: buckets.map((b) => b.count),
          backgroundColor: ['#94a3b8', '#4f46e5', '#f59e0b', '#10b981'],
          hoverOffset: 6,
          borderWidth: 3,
          borderColor: '#ffffff'
        }
      ]
    };
  });

  protected readonly statusChartOptions: ChartConfiguration<'doughnut'>['options'] = {
    responsive: true,
    maintainAspectRatio: false,
    cutout: '68%',
    plugins: {
      legend: {
        position: 'bottom',
        labels: {
          color: '#475569',
          usePointStyle: true,
          padding: 16
        }
      }
    }
  };

  protected readonly priorityChartData = computed<ChartData<'bar'>>(() => {
    const buckets = this.taskStatistics()?.byPriority ?? [];
    return {
      labels: buckets.map((b) => b.label),
      datasets: [
        {
          label: 'Tasks',
          data: buckets.map((b) => b.count),
          backgroundColor: ['#06b6d4', '#4f46e5', '#f59e0b', '#ef4444'],
          borderRadius: 10,
          maxBarThickness: 42
        }
      ]
    };
  });

  protected readonly priorityChartOptions: ChartConfiguration<'bar'>['options'] = {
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
          color: '#64748b',
          precision: 0
        },
        grid: {
          color: '#e2e8f0'
        },
        border: {
          display: false
        }
      },
      x: {
        ticks: {
          color: '#64748b'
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

  ngOnInit(): void {
    this.loadDashboard();
  }

  protected openCommandBar(): void {
    this.commandCenter.open();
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
