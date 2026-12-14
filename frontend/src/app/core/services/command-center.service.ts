import { Injectable, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { Observable, catchError, filter, forkJoin, map, of } from 'rxjs';
import { UserRole } from '../models/auth.models';
import { ProjectSummary } from '../models/project.models';
import { TaskSummary } from '../models/task.models';
import { LucideIconName } from '../../shared/components/tf-icon/tf-icon.component';
import { AuthService } from './auth.service';
import { ProjectService } from './project.service';
import { TaskService } from './task.service';

export interface CommandItem {
  id: string;
  label: string;
  description: string;
  route: string;
  queryParams?: Record<string, string>;
  icon: LucideIconName;
  category: 'Module' | 'Action' | 'Recent' | 'Project' | 'Task';
  roles?: readonly UserRole[];
  keywords?: string;
}

const RECENT_STORAGE_KEY = 'taskflow_recent_modules';

@Injectable({
  providedIn: 'root'
})
export class CommandCenterService {
  private readonly authService = inject(AuthService);
  private readonly projectService = inject(ProjectService);
  private readonly taskService = inject(TaskService);
  private readonly router = inject(Router);

  readonly isOpen = signal(false);
  readonly recentIds = signal<string[]>(this.loadRecentIds());

  private readonly baseCommands: readonly CommandItem[] = [
    {
      id: 'mod-dashboard',
      label: 'Dashboard Overview',
      description: 'KPIs, task charts, project progress, and activity feed',
      route: '/dashboard',
      icon: 'layout-dashboard',
      category: 'Module',
      keywords: 'home analytics summary metrics charts'
    },
    {
      id: 'mod-projects',
      label: 'Projects Directory',
      description: 'Browse accessible projects, timelines, and members',
      route: '/projects',
      icon: 'folder-kanban',
      category: 'Module',
      keywords: 'workspaces teams members'
    },
    {
      id: 'mod-tasks',
      label: 'Task Explorer',
      description: 'Search, filter, assign, and update project tasks',
      route: '/tasks',
      icon: 'check-square',
      category: 'Module',
      keywords: 'todo work items deadlines'
    },
    {
      id: 'mod-board',
      label: 'Kanban Board',
      description: 'Interactive 4-column drag-and-drop workflow board',
      route: '/board',
      icon: 'columns-3',
      category: 'Module',
      keywords: 'scrum columns cards drag drop'
    },
    {
      id: 'mod-users',
      label: 'User Administration',
      description: 'Manage workspace roles and user activation status',
      route: '/users',
      icon: 'users',
      category: 'Module',
      roles: ['Admin'],
      keywords: 'team admin roles access'
    },
    {
      id: 'mod-profile',
      label: 'Profile & Security',
      description: 'Update account display name and password',
      route: '/profile',
      icon: 'user',
      category: 'Module',
      keywords: 'account settings password'
    },
    {
      id: 'act-new-project',
      label: 'Create New Project',
      description: 'Launch a new workspace project and assign ownership',
      route: '/projects/new',
      icon: 'plus',
      category: 'Action',
      roles: ['Admin', 'ProjectManager'],
      keywords: 'add project start'
    },
    {
      id: 'act-new-task',
      label: 'Create New Task',
      description: 'Create and assign a new task in a managed project',
      route: '/tasks/new',
      icon: 'plus',
      category: 'Action',
      roles: ['Admin', 'ProjectManager'],
      keywords: 'add task work item'
    }
  ];

  readonly availableCommands = computed(() => {
    const role = this.authService.currentUser()?.role;
    return this.baseCommands.filter(
      (cmd) => !cmd.roles || (role !== undefined && cmd.roles.includes(role))
    );
  });

  readonly recentCommands = computed(() => {
    const mapById = new Map(this.availableCommands().map((c) => [c.id, c]));
    return this.recentIds()
      .map((id) => mapById.get(id))
      .filter((item): item is CommandItem => item !== undefined)
      .map((item) => ({ ...item, category: 'Recent' as const }));
  });

  constructor() {
    this.router.events
      .pipe(filter((event): event is NavigationEnd => event instanceof NavigationEnd))
      .subscribe((event) => {
        this.recordRoute(event.urlAfterRedirects);
      });
  }

  open(): void {
    this.isOpen.set(true);
  }

  close(): void {
    this.isOpen.set(false);
  }

  toggle(): void {
    this.isOpen.update((v) => !v);
  }

  searchLiveData(query: string): Observable<CommandItem[]> {
    const term = query.trim();
    if (term.length < 2 || !this.authService.isAuthenticated()) {
      return of([]);
    }

    return forkJoin({
      projects: this.projectService.getProjects(term, '', 1, 4).pipe(
        map((res) => res.items),
        catchError(() => of([] as ProjectSummary[]))
      ),
      tasks: this.taskService.getTasks({ search: term, page: 1, pageSize: 4 }).pipe(
        map((res) => res.items),
        catchError(() => of([] as TaskSummary[]))
      )
    }).pipe(
      map(({ projects, tasks }) => [
        ...projects.map<CommandItem>((p) => ({
          id: `proj-${p.id}`,
          label: p.projectName,
          description: `Project · ${p.status} · Manager: ${p.managerName}`,
          route: `/projects/${p.id}`,
          icon: 'folder-kanban',
          category: 'Project'
        })),
        ...tasks.map<CommandItem>((t) => ({
          id: `task-${t.id}`,
          label: t.title,
          description: `Task · ${t.projectName} · ${t.priority} · ${t.status}`,
          route: `/tasks/${t.id}`,
          icon: 'check-square',
          category: 'Task'
        }))
      ])
    );
  }

  private recordRoute(url: string): void {
    const cleanUrl = url.split('?')[0];
    const match = this.baseCommands.find((cmd) => cmd.route === cleanUrl);
    if (!match) {
      return;
    }

    this.recentIds.update((prev) => {
      const next = [match.id, ...prev.filter((id) => id !== match.id)].slice(0, 4);
      this.saveRecentIds(next);
      return next;
    });
  }

  private loadRecentIds(): string[] {
    try {
      const raw = sessionStorage.getItem(RECENT_STORAGE_KEY);
      if (!raw) return [];
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [];
    } catch {
      return [];
    }
  }

  private saveRecentIds(ids: string[]): void {
    try {
      sessionStorage.setItem(RECENT_STORAGE_KEY, JSON.stringify(ids));
    } catch {
      // Ignore storage failures in restricted test/browser contexts.
    }
  }
}
