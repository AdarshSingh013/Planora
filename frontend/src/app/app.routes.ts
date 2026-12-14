import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { MainLayoutComponent } from './layout/main-layout/main-layout.component';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () =>
      import('./features/landing/landing.component').then((m) => m.LandingComponent)
  },
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/login/login.component').then((m) => m.LoginComponent)
  },
  {
    path: 'register',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/register/register.component').then((m) => m.RegisterComponent)
  },
  {
    path: '',
    component: MainLayoutComponent,
    canActivate: [authGuard],
    children: [
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent)
      },
      {
        path: 'users',
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        loadComponent: () =>
          import('./features/users/user-list/user-list.component').then((m) => m.UserListComponent)
      },
      {
        path: 'projects',
        loadComponent: () =>
          import('./features/projects/projects-list/projects-list.component').then(
            (m) => m.ProjectsListComponent
          )
      },
      {
        path: 'projects/new',
        canActivate: [roleGuard],
        data: { roles: ['Admin', 'ProjectManager'] },
        loadComponent: () =>
          import('./features/projects/project-form/project-form.component').then(
            (m) => m.ProjectFormComponent
          )
      },
      {
        path: 'projects/:id',
        loadComponent: () =>
          import('./features/projects/project-detail/project-detail.component').then(
            (m) => m.ProjectDetailComponent
          )
      },
      {
        path: 'projects/:id/edit',
        canActivate: [roleGuard],
        data: { roles: ['Admin', 'ProjectManager'] },
        loadComponent: () =>
          import('./features/projects/project-form/project-form.component').then(
            (m) => m.ProjectFormComponent
          )
      },
      {
        path: 'projects/:id/board',
        loadComponent: () =>
          import('./features/board/kanban-board/kanban-board.component').then(
            (m) => m.KanbanBoardComponent
          )
      },
      {
        path: 'board',
        loadComponent: () =>
          import('./features/board/kanban-board/kanban-board.component').then(
            (m) => m.KanbanBoardComponent
          )
      },
      {
        path: 'tasks',
        loadComponent: () =>
          import('./features/tasks/tasks-list/tasks-list.component').then(
            (m) => m.TasksListComponent
          )
      },
      {
        path: 'tasks/new',
        canActivate: [roleGuard],
        data: { roles: ['Admin', 'ProjectManager'] },
        loadComponent: () =>
          import('./features/tasks/task-form/task-form.component').then(
            (m) => m.TaskFormComponent
          )
      },
      {
        path: 'tasks/:id',
        loadComponent: () =>
          import('./features/tasks/task-detail/task-detail.component').then(
            (m) => m.TaskDetailComponent
          )
      },
      {
        path: 'tasks/:id/edit',
        canActivate: [roleGuard],
        data: { roles: ['Admin', 'ProjectManager'] },
        loadComponent: () =>
          import('./features/tasks/task-form/task-form.component').then(
            (m) => m.TaskFormComponent
          )
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./features/profile/profile.component').then((m) => m.ProfileComponent)
      }
    ]
  },
  {
    path: '**',
    redirectTo: 'dashboard'
  }
];
