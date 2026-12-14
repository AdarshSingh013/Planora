# TaskFlow

TaskFlow is a full-stack project and task management web application where individuals and small teams organize projects, assign work, track progress and deadlines, collaborate via task comments, and monitor productivity from a centralized dashboard.

---

## 1. Project Overview

**Problem.** Small teams struggle to manage several projects simultaneously, track task progress and deadlines, clarify ownership, monitor productivity, and keep discussion attached to the specific task it concerns.

**Solution.** TaskFlow provides a responsive SaaS web platform built on ASP.NET Core (.NET 10), Entity Framework Core 10, SQL Server 2022, and Angular 22 featuring secure JWT authentication, database-backed role and resource authorization, user administration, project and membership management, full task management with server-side filtering and pagination, an interactive four-column Kanban board with task comments, a role-scoped Dashboard & Analytics hub with Chart.js visualizations and an activity feed, and an in-app notification system with an hourly UTC deadline reminder worker.

See [prd_hcl.md](prd_hcl.md) and [architecture_hcl.md](architecture_hcl.md) for the product requirements and system architecture specifications.

---

## 2. Technology Stack

| Area | Technology |
|---|---|
| **Frontend** | Angular 22 (Standalone Components), `@angular/cdk` (Drag & Drop), `ng2-charts` + Chart.js, TypeScript 6, Angular Router, RxJS, Reactive Forms, Bootstrap 5, Bootstrap Icons |
| **Backend** | .NET 10 (LTS), ASP.NET Core Web API, Entity Framework Core 10, C#, Dependency Injection |
| **Database** | SQL Server 2022 |
| **Authentication** | JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`), ASP.NET Core `PasswordHasher<User>` |
| **Logging & Docs** | Serilog (Console + rolling File sink), built-in .NET 10 OpenAPI (`/openapi/v1.json`) + Swagger UI (`/swagger`) |
| **Testing** | xUnit, Moq, `Microsoft.AspNetCore.Mvc.Testing`, EF Core SQLite in-memory; Vitest + jsdom (`ng test`) |
| **DevOps** | Docker, Docker Compose, Nginx (`1.27-alpine`), GitHub Actions CI, Git |

---

## 3. Architecture and Folder Structure

TaskFlow is a **modular monolith** (`Controller → Service → TaskFlowDbContext → SQL Server`) paired with an Angular 22 SPA. In Docker Compose deployments, Nginx serves the production Angular bundle and reverse-proxies `/api/*` and `/health` to the internal `api` container; during local development, `frontend/proxy.conf.json` forwards `/api/*` to Kestrel.

```mermaid
flowchart LR
    B[Browser] -->|HTTP :8080| N[Nginx SPA + Reverse Proxy]
    N -->|/api & /health| A[TaskFlow.Api .NET 10]
    A -->|EF Core 10| D[(SQL Server 2022)]
```

```text
TaskFlow_Project/
├── backend/
│   ├── TaskFlow.Api/
│   │   ├── Background/
│   │   │   ├── DeadlineReminderProcessor.cs
│   │   │   └── DeadlineReminderService.cs
│   │   ├── Controllers/
│   │   │   ├── AuthController.cs
│   │   │   ├── DashboardController.cs
│   │   │   ├── HealthController.cs
│   │   │   ├── NotificationsController.cs
│   │   │   ├── ProjectsController.cs
│   │   │   ├── TasksController.cs
│   │   │   └── UsersController.cs
│   │   ├── Data/
│   │   │   ├── Configurations/
│   │   │   │   ├── ActivityLogConfiguration.cs
│   │   │   │   ├── CommentConfiguration.cs
│   │   │   │   ├── NotificationConfiguration.cs
│   │   │   │   ├── ProjectConfiguration.cs
│   │   │   │   ├── ProjectMemberConfiguration.cs
│   │   │   │   ├── TaskItemConfiguration.cs
│   │   │   │   └── UserConfiguration.cs
│   │   │   ├── Migrations/
│   │   │   │   ├── 20261209082409_InitialCreate.cs
│   │   │   │   ├── 20261209150850_AddUsersTable.cs
│   │   │   │   ├── 20261209155412_AddProjectsAndMembers.cs
│   │   │   │   ├── 20261210082319_AddTasksTable.cs
│   │   │   │   ├── 20261210120934_AddCommentsTable.cs
│   │   │   │   ├── 20261210131712_AddActivityLogsTable.cs
│   │   │   │   └── 20261210133435_AddNotificationsTable.cs
│   │   │   ├── AdminSeedOptions.cs
│   │   │   ├── DatabaseHealthCheck.cs
│   │   │   ├── DatabaseSeeder.cs
│   │   │   └── TaskFlowDbContext.cs
│   │   ├── Dtos/
│   │   │   ├── Auth/
│   │   │   ├── Comments/
│   │   │   ├── Common/
│   │   │   ├── Dashboard/
│   │   │   ├── Notifications/
│   │   │   ├── Projects/
│   │   │   ├── Tasks/
│   │   │   ├── Users/
│   │   │   └── HealthResponseDto.cs
│   │   ├── Entities/
│   │   │   ├── ActivityLog.cs
│   │   │   ├── Comment.cs
│   │   │   ├── Notification.cs
│   │   │   ├── NotificationType.cs
│   │   │   ├── Project.cs
│   │   │   ├── ProjectMember.cs
│   │   │   ├── ProjectStatus.cs
│   │   │   ├── TaskItem.cs
│   │   │   ├── TaskItemStatus.cs
│   │   │   ├── TaskPriority.cs
│   │   │   ├── User.cs
│   │   │   └── UserRole.cs
│   │   ├── Middleware/
│   │   │   ├── AppExceptions.cs
│   │   │   └── GlobalExceptionHandler.cs
│   │   ├── Services/
│   │   │   ├── AuthPolicies.cs
│   │   │   ├── AuthService.cs / IAuthService.cs
│   │   │   ├── CommentService.cs / ICommentService.cs
│   │   │   ├── CurrentUser.cs / ICurrentUser.cs
│   │   │   ├── DashboardService.cs / IDashboardService.cs
│   │   │   ├── JwtOptions.cs / JwtTokenService.cs / IJwtTokenService.cs
│   │   │   ├── NotificationService.cs / INotificationService.cs
│   │   │   ├── ProjectAccessService.cs / IProjectAccessService.cs
│   │   │   ├── ProjectService.cs / IProjectService.cs
│   │   │   ├── TaskNotificationHelper.cs
│   │   │   ├── TaskService.cs / ITaskService.cs
│   │   │   └── UserService.cs / IUserService.cs
│   │   └── Program.cs
│   ├── TaskFlow.Tests/
│   │   ├── AuthIntegrationTests.cs
│   │   ├── AuthServiceTests.cs
│   │   ├── CommentAndBoardServiceTests.cs
│   │   ├── DashboardServiceTests.cs
│   │   ├── DatabaseSeederTests.cs
│   │   ├── DeadlineReminderTests.cs
│   │   ├── GlobalExceptionHandlerTests.cs
│   │   ├── HealthEndpointTests.cs
│   │   ├── JwtTokenServiceTests.cs
│   │   ├── NotificationServiceTests.cs
│   │   ├── Phase3IntegrationTests.cs
│   │   ├── Phase4IntegrationTests.cs
│   │   ├── Phase5IntegrationTests.cs
│   │   ├── Phase6IntegrationTests.cs
│   │   ├── Phase7IntegrationTests.cs
│   │   ├── ProjectServiceTests.cs
│   │   ├── SecurityHardeningTests.cs
│   │   ├── TaskFlowDbContextTests.cs
│   │   ├── TaskServiceTests.cs
│   │   └── UserServiceTests.cs
│   ├── .dockerignore
│   ├── Dockerfile
│   ├── dotnet-tools.json
│   └── TaskFlow.slnx
├── frontend/src/app/
│   ├── core/               # guards, interceptors, models, services, validators
│   ├── features/
│   │   ├── auth/           # login, register
│   │   ├── board/          # kanban-board (4-column CDK drag-and-drop board)
│   │   ├── dashboard/      # role-scoped summary cards, Chart.js charts, progress & activity feed
│   │   ├── profile/        # account profile & password management
│   │   ├── projects/       # projects-list, project-form, project-detail
│   │   ├── tasks/          # tasks-list, task-form, task-detail (+ task comments)
│   │   └── users/          # admin user-list
│   ├── layout/             # main-layout, sidebar, topbar (+ notification bell & panel)
│   └── shared/             # status-badge, confirm-dialog, pagination
├── frontend/.dockerignore
├── frontend/Dockerfile
├── frontend/nginx.conf
├── .github/workflows/ci.yml
├── .env.example
├── .gitignore
├── docker-compose.yml
└── README.md
```

---

## 4. User Roles and Permission Matrix

| Action | Admin | Project Manager (PM) | Team Member |
|---|---|---|---|
| List all users, change roles, activate/deactivate | Yes | No | No |
| Retrieve active users (`id`, `fullName`, `email`) | Yes | Yes | No |
| View projects | All | Managed or joined | Joined only |
| Create project | Yes (can assign manager) | Yes (becomes manager) | No |
| Edit or delete project; manage members | Yes | Managed projects only | No |
| Assign or change project manager | Yes | No | No |
| View tasks | All projects | Managed or joined projects | Joined projects |
| View project Kanban board | All projects | Managed or joined projects | Joined projects |
| Create, edit, assign, delete tasks | All projects | Managed projects only | No |
| Change task status / drag Kanban card | Any task | Managed projects (or own assigned) | Own assigned tasks only |
| View & add task comments | All projects | Managed or joined projects | Joined projects |
| View dashboard metrics, charts, progress & activity | All projects | Managed or joined projects | Joined projects |
| View & mark own in-app notifications read | Own only | Own only | Own only |
| Self-register | Creates Team Member | Creates Team Member | Creates Team Member |

---

## 5. Authentication and Authorization Overview

- **JWT Bearer + Database Validation:** `JwtTokenService` signs 60-minute HMAC-SHA256 JWTs (`sub`, `NameIdentifier`, `Email`, `Name`, `Role`, `jti`). On every authenticated API request, `JwtBearerEvents.OnTokenValidated` queries `TaskFlowDbContext.Users` (`AsNoTracking()`) to confirm `IsActive == true` and replaces role/name/email claims from SQL Server so deactivation and role changes take effect immediately.
- **Two-Layer Authorization:** Endpoint policies (`AdminOnly`, `ProjectManagerOrAdmin`, `AuthenticatedUser`) combine with `ICurrentUser` and `ProjectAccessService` resource checks (`404 Not Found` when invisible; `403 Forbidden` when visible without mutation permissions).
- **Security Controls:** `PasswordHasher<User>`, IP rate limiting (`429`) on `/api/auth/register` and `/api/auth/login`, RFC 7807 Problem Details errors without stack traces, Serilog logs without passwords/JWTs, and `sessionStorage`-only frontend token persistence.

---

## 6. Task Management Features

- **Tasks List (`/tasks`):** Displays task title, project, assignee (`Unassigned` when null), priority badge, status badge / quick inline status selector (when authorized), due date with overdue indicator, and role-appropriate Edit/Delete controls.
- **Create & Edit Task (`/tasks/new`, `/tasks/:id/edit`):** Reactive Forms accessible only to Admins and Project Managers. Create mode shows only projects the user can manage and dynamically loads project members for the assignee dropdown.
- **Task Details (`/tasks/:id`):** Shows full metadata (title, description, project link, creator, assignee, priority, status, due date, UTC created/updated timestamps), status update control (for Admin, managing PM, or assigned Team Member), Edit/Delete actions with confirmation dialog, link to the project's Kanban board, and chronological task comments.
- **Kanban Board (`/board`, `/projects/:id/board`):** Interactive four-column project board (`To Do`, `In Progress`, `In Review`, `Completed`) displaying column task counts and task cards (title link to `/tasks/:id`, assignee, priority badge, and due date). Built with `@angular/cdk` Drag & Drop using optimistic column updates, `PATCH /api/tasks/{id}/status` persistence, automatic card rollback + error banner when updates fail, assignee filtering, project switcher, loading/empty/error states, and locked drag state for cards where `canChangeStatus` is false.
- **Task Comments (`/tasks/:id`):** Displays chronological comments (`AuthorName`, UTC timestamp, message), enforces non-whitespace validation (`<= 2000` characters), disables submit while posting to prevent duplicate submissions, and appends new comments with server-derived authorship from `ICurrentUser`.
- **Dashboard & Analytics (`/dashboard`):** Role-scoped SaaS dashboard powered by `DashboardService` SQL aggregations and `ng2-charts` / Chart.js (`lazy`-loaded):
  - **Six Summary KPI Cards:** `Total Projects`, `Active Projects`, `Total Tasks`, `Completed Tasks`, `Pending Tasks`, and `Overdue Tasks` (evaluated against UTC date via `TimeProvider`).
  - **Task Analytics Charts:** Doughnut chart for **Tasks by Status** (`To Do`, `In Progress`, `In Review`, `Completed`) and bar chart for **Tasks by Priority** (`Low`, `Medium`, `High`, `Critical`), always returning zero-count buckets and showing loading/empty/error states.
  - **Project Completion Progress:** Per-project `(Completed Tasks / Total Tasks) × 100` (`0%` when a project has no tasks) with progress bars and project links.
  - **Recent Activity Feed:** Newest-first activity log across accessible projects recording `ProjectCreated`, `ProjectUpdated`, `MemberAdded`, `MemberRemoved`, `TaskCreated`, `TaskUpdated`, `TaskStatusChanged`, `TaskAssigned`, `TaskDeleted`, and `CommentAdded` atomically within the triggering `SaveChangesAsync` call.
- **In-App Notifications & Deadline Reminders (Topbar Bell):**
  - **Supported `NotificationType` Values:** `TaskAssigned`, `TaskStatusChanged`, `CommentAdded`, and `DeadlineReminder`.
  - **Event Rules:** Notifications are queued atomically inside `TaskService` and `CommentService`, never notify the acting user, exclude inactive users, enforce project membership/visibility, and avoid duplicate per-event entries.
  - **Hourly UTC Reminder Worker (`DeadlineReminderService`):** Hosted `BackgroundService` triggering a scoped `DeadlineReminderProcessor` every hour via `PeriodicTimer` and `TimeProvider`. Scans unfinished tasks assigned to active users due today or tomorrow (UTC), prevents duplicates via `ReminderForDate` checks and the SQL Server filtered unique index `IX_Notifications_UserId_TaskId_ReminderForDate` (`[ReminderForDate] IS NOT NULL`), and logs execution/failures through Serilog without stopping the worker loop.
  - **Topbar Notification Panel (`TopbarComponent` + `NotificationService`):** Displays the unread badge count, polls `GET /api/notifications` every 60 seconds without duplicate subscriptions, supports mark-as-read with double-click protection, shows loading/empty/error states, and navigates directly to `/tasks/:id`.
- **Project Integration:** Project Details (`/projects/:id`) includes shortcuts to the project's Kanban board (`/projects/:id/board`), project tasks (`/tasks?projectId=...`), and task creation.

---

## 7. Task Entity and Database Relationships

Applied migrations in `backend/TaskFlow.Api/Data/Migrations/`:
1. `20261209082409_InitialCreate`
2. `20261209150850_AddUsersTable`
3. `20261209155412_AddProjectsAndMembers`
4. `20261210082319_AddTasksTable`
5. `20261210120934_AddCommentsTable`
6. `20261210131712_AddActivityLogsTable`
7. `20261210133435_AddNotificationsTable`

**Database Tables & Relationships:**
- **`Users`:** `Id` (PK), `FullName`, `Email` (Unique `IX_Users_Email`), `PasswordHash`, `Role` (string), `IsActive` (default `true`), `CreatedAt` (UTC).
- **`Projects`:** `Id` (PK), `ProjectName`, `Description`, `StartDate` (`date`), `EndDate` (`date`), `Status` (string), `ManagerId` (FK → `Users.Id`, `Restrict`), `CreatedBy` (FK → `Users.Id`, `Restrict`), `CreatedAt` (UTC), check constraint `EndDate >= StartDate`.
- **`ProjectMembers`:** `Id` (PK), `ProjectId` (FK → `Projects.Id`, `Cascade`), `UserId` (FK → `Users.Id`, `Restrict`), `JoinedAt` (UTC), unique index `(ProjectId, UserId)`.
- **`Tasks` (`TaskItem`):** `Id` (PK), `Title` (`nvarchar(200)`), `Description` (`nvarchar(4000)`), `ProjectId` (FK → `Projects.Id`, `Cascade`), `AssignedTo` (nullable FK → `Users.Id`, `Restrict`), `CreatedBy` (FK → `Users.Id`, `Restrict`), `Priority` (string), `Status` (string), `DueDate` (nullable `date`), `CreatedAt` (UTC), `UpdatedAt` (UTC).
- **`Comments`:** `Id` (PK), `TaskId` (FK → `Tasks.Id`, `Cascade`), `UserId` (FK → `Users.Id`, `Restrict`), `Message` (`nvarchar(2000)`), `CreatedAt` (UTC), index `(TaskId, CreatedAt)`.
- **`ActivityLogs`:** `Id` (PK), `ProjectId` (FK → `Projects.Id`, `Cascade`), `UserId` (FK → `Users.Id`, `Restrict`), `Action` (`nvarchar(100)`), `Description` (`nvarchar(500)`), `CreatedAt` (UTC), index `(ProjectId, CreatedAt)`.
- **`Notifications`:** `Id` (PK), `UserId` (FK → `Users.Id`, `Restrict`), `TaskId` (nullable FK → `Tasks.Id`, `Cascade`), `Message` (`nvarchar(500)`), `Type` (string), `IsRead` (default `false`), `ReminderForDate` (nullable `date`), `CreatedAt` (UTC), indexes `(UserId, IsRead)`, `(UserId, CreatedAt)`, and filtered unique index `(UserId, TaskId, ReminderForDate)` where `[ReminderForDate] IS NOT NULL`.
- **Task Indexes:** `(ProjectId, Status)`, `(AssignedTo, Status)`, `DueDate`, `CreatedBy`.

---

## 8. Task Status and Priority Definitions

- **Priorities (`TaskPriority`):** `Low`, `Medium` (default when omitted on creation), `High`, `Critical`.
- **Statuses (`TaskItemStatus`):** `ToDo` (`To Do` — forced default on creation), `InProgress` (`In Progress`), `InReview` (`In Review`), `Completed`.
- **Pending & Overdue Definitions:**
  - **Pending Task:** Any task whose status is not `Completed`.
  - **Overdue Task (`isOverdue`):** `DueDate` is earlier than today's UTC date (`< todayUtc`) and `Status != Completed`.

---

## 9. Task Creation and Assignment Rules

- Tasks must belong to an existing project (`ProjectId`).
- Only an Admin or the project's managing PM can create, edit, assign, or delete tasks.
- `CreatedBy`, `CreatedAt`, `UpdatedAt`, and initial `Status = ToDo` are always set on the server.
- Tasks may remain unassigned (`AssignedTo = null`).
- When an assignee is specified, the user must exist, be **active** (`IsActive == true`), and be a **member of the task's project** (`ProjectMembers`).
- Removing a member from a project (`DELETE /api/projects/{id}/members/{userId}`) transactionally unassigns their unfinished tasks (`Status != Completed`) in that project while keeping completed tasks intact.

---

## 10. Task Authorization and Business Rules

- **Admin:** Views and manages tasks across all projects.
- **Project Manager:** Views tasks in managed or joined projects; creates, edits, assigns, and deletes tasks **only** in projects they manage (`403 Forbidden` in joined-only projects).
- **Team Member:** Views tasks in joined projects (`404 Not Found` for tasks in non-joined projects); updates status **only** on tasks assigned to them (`403 Forbidden` on unassigned/other users' tasks); cannot create, edit, assign, or delete tasks (`403 Forbidden`).
- **Status Transitions:** Any task status can move to any other valid status (`ToDo`, `InProgress`, `InReview`, `Completed`).

---

## 11. API Endpoint Documentation

Base path: `/api` (local default: `http://localhost:5200/api`)

| Method | Endpoint | Permission | Notes |
|---|---|---|---|
| `GET` | `/health` | Public | Readiness probe (`200` Healthy / `503` Unhealthy) |
| `GET` | `/api/health` | Public | API & database connectivity status |
| `POST` | `/api/auth/register` | Public (Rate limited) | Registers `TeamMember` (`201`, `400`, `409`, `429`) |
| `POST` | `/api/auth/login` | Public (Rate limited) | Issues 60-min JWT (`200`, `400`, `401`, `429`) |
| `GET` | `/api/auth/me` | Signed in | Current user profile (`200`, `401`) |
| `PUT` | `/api/auth/me` | Signed in | Update current user's `FullName` (`200`, `400`, `401`) |
| `PUT` | `/api/auth/me/password` | Signed in | Change password (`204`, `400`, `401`) |
| `GET` | `/api/users` | Admin; PM (active only) | Paginated search (`search`, `page`, `pageSize`) |
| `PATCH` | `/api/users/{id}/role` | Admin | Update user role (`200`, `400`, `403`, `404`) |
| `PATCH` | `/api/users/{id}/status` | Admin | Activate/deactivate user (`200`, `400`, `403`, `404`) |
| `GET` | `/api/projects` | Signed in (filtered) | Paginated search & status filter |
| `GET` | `/api/projects/{id}` | Project member / Admin | `404` if missing or not visible |
| `POST` | `/api/projects` | Admin, PM | Creates project (`201`, `400`, `403`) |
| `PUT` | `/api/projects/{id}` | Admin, managing PM | Updates project (`200`, `400`, `403`, `404`) |
| `DELETE` | `/api/projects/{id}` | Admin, managing PM | Cascades to members & tasks (`204`, `403`, `404`) |
| `GET` | `/api/projects/{id}/members` | Project member / Admin | Lists project members (`200`, `404`) |
| `GET` | `/api/projects/{id}/board` | Project member / Admin | 4-column Kanban cards, optional `?assignedTo=` (`200`, `404`) |
| `POST` | `/api/projects/{id}/members` | Admin, managing PM | Adds active user (`201`, `400`, `403`, `404`, `409`) |
| `DELETE` | `/api/projects/{id}/members/{userId}` | Admin, managing PM | Unassigns unfinished tasks (`204`, `400`, `403`, `404`) |
| `GET` | `/api/tasks` | Signed in (filtered) | Server-side search, filters, and pagination (`200`, `400`) |
| `GET` | `/api/tasks/{id}` | Project member / Admin | Task details (`200`, `404`) |
| `POST` | `/api/tasks` | Admin, managing PM | Create task (`201`, `400`, `403`, `404`) |
| `PUT` | `/api/tasks/{id}` | Admin, managing PM | Update task (`200`, `400`, `403`, `404`) |
| `PATCH` | `/api/tasks/{id}/status` | Admin, managing PM, assignee | Update task status (`200`, `400`, `403`, `404`) |
| `PATCH` | `/api/tasks/{id}/assign` | Admin, managing PM | Assign/unassign task (`200`, `400`, `403`, `404`) |
| `DELETE` | `/api/tasks/{id}` | Admin, managing PM | Delete task (`204`, `403`, `404`) |
| `GET` | `/api/tasks/{id}/comments` | Project member / Admin | Chronological task comments (`200`, `404`) |
| `POST` | `/api/tasks/{id}/comments` | Project member / Admin | Add comment as authenticated user (`201`, `400`, `404`) |
| `GET` | `/api/dashboard/summary` | Signed in (scoped) | Project/task summary KPIs (`200`) |
| `GET` | `/api/dashboard/project-progress` | Signed in (scoped) | Project completion % list (`200`) |
| `GET` | `/api/dashboard/task-statistics` | Signed in (scoped) | Task counts grouped by status & priority (`200`) |
| `GET` | `/api/dashboard/recent-activity` | Signed in (scoped) | Newest-first activity feed, `?limit=10` max `50` (`200`, `400`) |
| `GET` | `/api/notifications` | Own only | Paginated notifications & `unreadCount` (`200`, `?unreadOnly=`) |
| `PATCH` | `/api/notifications/{id}/read` | Own only | Marks notification read (`200`, `404` if missing/other user) |

Swagger UI (Development): `http://localhost:5200/swagger` · OpenAPI JSON: `http://localhost:5200/openapi/v1.json`.

---

## 12. Search, Filtering, and Pagination Behavior

`GET /api/tasks` filters in SQL via EF Core LINQ (`AsNoTracking()`) after applying `ProjectAccessService.ApplyVisibleTasksFilter`:
- **Query Parameters:** `search` (title substring), `projectId`, `status`, `priority`, `assignedTo`, `dueFrom`, `dueTo`, `page` (default `1`), `pageSize` (default `20`, max `100`).
- **Response Format:** `{ items, page, pageSize, totalCount }`.
- **Ordering:** Non-completed tasks first, tasks with due dates ordered earliest-first (null due dates after), then most recently updated.

---

## 13. Database Migration Instructions

```powershell
cd backend
dotnet tool restore

# Create a migration (for future schema changes)
dotnet ef migrations add <MigrationName> --project TaskFlow.Api/TaskFlow.Api.csproj --startup-project TaskFlow.Api/TaskFlow.Api.csproj --output-dir Data/Migrations

# Apply migrations to SQL Server 2022
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=TaskFlowDb;User Id=sa;Password=YourStrong!DevPassword123;TrustServerCertificate=True;"
dotnet ef database update --project TaskFlow.Api/TaskFlow.Api.csproj --startup-project TaskFlow.Api/TaskFlow.Api.csproj
```

---

## 14. Environment Variables and Setup

Copy `.env.example` to `.env` (never commit `.env`):

| Variable | Purpose | Example |
|---|---|---|
| `SA_PASSWORD` | Docker SQL Server `sa` password (required for Compose) | `replace-with-strong-sql-server-password-123!` |
| `DB_PORT` | Host port mapped to SQL Server `1433` | `1433` |
| `WEB_PORT` | Host port mapped to Nginx SPA entrypoint | `8080` |
| `ASPNETCORE_ENVIRONMENT` | Runtime host environment (`Development` or `Production`) | `Production` |
| `ConnectionStrings__DefaultConnection` | Local dev SQL Server 2022 connection string | `Server=localhost,1433;Database=TaskFlowDb;User Id=sa;Password=replace-with-strong-sql-server-password-123!;TrustServerCertificate=True;` |
| `Jwt__Key` | HMAC-SHA256 signing key (`>= 32` chars; required in Production) | `replace-with-at-least-32-character-secret-key` |
| `Jwt__Issuer` / `Jwt__Audience` | JWT validation issuer & audience | `TaskFlow.Api` / `TaskFlow.Web` |
| `Jwt__ExpirationMinutes` | JWT expiration duration | `60` |
| `SeedAdmin__FullName` | Initial Admin display name | `System Administrator` |
| `SeedAdmin__Email` | Initial Admin email (skips if blank) | `admin@taskflow.local` |
| `SeedAdmin__Password` | Initial Admin password (skips if blank) | `replace-with-strong-admin-password` |
| `Cors__AllowedOrigins__0` | Allowed origin for local Angular dev server | `http://localhost:4200` |

---

## 15. Startup & Deployment Commands

### A. Docker Compose (Full Containerized Stack)

```powershell
# 1. Copy .env.example to .env and replace placeholder passwords/JWT key
Copy-Item .env.example .env

# 2. Validate configuration, build multi-stage images, and start db -> api -> web
docker compose config --quiet
docker compose build
docker compose up -d --wait

# 3. Access the application via Nginx (proxies /api and /health internally to api:8080)
# Frontend SPA: http://localhost:8080
# Health check: http://localhost:8080/api/health
```

- **Container Architecture:**
  - `db`: SQL Server 2022 (`mcr.microsoft.com/mssql/server:2022-latest`), persisted via named volume `taskflow_sql_data`, `sqlcmd` health check.
  - `api`: Multi-stage `.NET 10` publish (`backend/Dockerfile`), runs as non-root `$APP_UID`, applies EF Core migrations at startup, validates `Jwt:Key` (`>= 32` bytes in `Production`), configures `ForwardedHeaders` for RFC 1918 proxy subnets, and exposes port `8080` internally on `taskflow_net`.
  - `web`: Multi-stage Angular 22 build served by `nginx:1.27-alpine` (`frontend/Dockerfile`, `frontend/nginx.conf`) with SPA `try_files` fallback, gzip, cache headers, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, and `Content-Security-Policy` headers.
- **GitHub Actions CI (`.github/workflows/ci.yml`):**
  - Runs on `push` / `pull_request` to `main` and `master`: backend restore/build/test, frontend `npm ci`/`ng test`/`ng build --configuration production`, `docker compose config --quiet`, and Docker image builds for both `backend` and `frontend`.

### B. Local Development Mode

```powershell
# 1. Start SQL Server 2022 via Docker
docker compose up -d --wait db

# 2. Run Backend API (http://localhost:5200)
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=TaskFlowDb;User Id=sa;Password=YourStrong!DevPassword123;TrustServerCertificate=True;"
$env:Jwt__Key = "replace-with-a-secure-key-at-least-32-chars"
$env:SeedAdmin__Email = "admin@taskflow.local"
$env:SeedAdmin__Password = "StrongAdminPassword123!"
cd backend
dotnet run --project TaskFlow.Api/TaskFlow.Api.csproj

# 3. Run Frontend Dev Server (http://localhost:4200, requires Node.js >= 22.22.3)
cd frontend
npm install
npm start
```

---

## 16. Testing Instructions and Results

- **Backend (`cd backend; dotnet test TaskFlow.Tests/TaskFlow.Tests.csproj`):**
  - **68 / 68 tests passed** (`HealthEndpointTests` ×4, `GlobalExceptionHandlerTests` ×1, `TaskFlowDbContextTests` ×1, `JwtTokenServiceTests` ×2, `DatabaseSeederTests` ×2, `AuthServiceTests` ×8, `AuthIntegrationTests` ×7, `UserServiceTests` ×6, `ProjectServiceTests` ×6, `Phase3IntegrationTests` ×1, `TaskServiceTests` ×6, `Phase4IntegrationTests` ×1, `CommentAndBoardServiceTests` ×5, `Phase5IntegrationTests` ×1, `DashboardServiceTests` ×6, `Phase6IntegrationTests` ×1, `NotificationServiceTests` ×4, `DeadlineReminderTests` ×2, `Phase7IntegrationTests` ×1, `SecurityHardeningTests` ×3).
  - Solution builds with `0` warnings and `0` errors.
- **Frontend (`cd frontend; npx ng test --watch=false; npm run build -- --configuration production`):**
  - **21 test files, 39 / 39 Vitest tests passed** (`auth.service`, `user.service`, `project.service`, `task.service`, `comment.service`, `dashboard.service`, `notification.service`, `auth.interceptor`, `api-error.interceptor`, `guards`, `login.component`, `register.component`, `profile.component`, `projects-list.component`, `project-form.component`, `tasks-list.component`, `task-form.component`, `task-detail.component`, `kanban-board.component`, `dashboard.component`, `topbar.component`).
  - Angular production build succeeded with `0` warnings and `0` errors (`Initial total: 627.85 kB`).
- **Docker Compose & SQL Server 2022 E2E Verification (`http://localhost:8080` via Nginx):**
  - Verified all 7 EF Core migrations applied to SQL Server 2022 (`TaskFlowDb`) including `IX_Notifications_UserId_TaskId_ReminderForDate` filtered unique index.
  - Verified `docker compose build`, `docker compose up -d --wait` (`db`, `api`, `web` all `Healthy`), Nginx SPA & CSP/security headers (`200`), `/api/health` (`Healthy` in `Production`), Admin/PM/Member/Outsider E2E workflows through Nginx (`BoardCols=4`, `DashProj=1`, `ActivityLatest=CommentAdded`, notifications, `404` outsider isolation), and data persistence across `docker compose restart api web`.

---

## 17. Screenshots

> Actual UI screenshots have not yet been captured and committed in `docs/screenshots/`.

- *Placeholder — Dashboard & Analytics (`/dashboard`)*
- *Placeholder — Topbar Notification Bell & Dropdown Panel*
- *Placeholder — Tasks List & Filters (`/tasks`)*
- *Placeholder — Task Details & Comments (`/tasks/:id`)*
- *Placeholder — Project Kanban Board (`/projects/:id/board`)*

---

## 18. Current Development Roadmap, Limitations & Next Steps

| Phase | Name | Status |
|---|---|---|
| **Phase 1** | **Project Foundation** | **Completed** |
| **Phase 2** | **Authentication & Authorization** | **Completed** |
| **Phase 3** | **User Administration & Project Management** | **Completed** |
| **Phase 4** | **Task Management** | **Completed** |
| **Phase 5** | **Kanban & Collaboration** | **Completed** |
| **Phase 6** | **Dashboard & Analytics** | **Completed** |
| **Phase 7** | **Notifications & Polish** | **Completed** |
| **Phase 8** | **Testing & Deployment** | **Completed (Local Docker + CI Verified)** |

**Known Limitations & Future Improvements:**
- No hosted cloud deployment target or TLS certificate termination is configured in this repository (local containerized HTTP via Nginx on `:8080` is verified).
- Notifications use 60-second HTTP polling (SignalR real-time push, email/SMS delivery, and browser push notifications are out of scope for v1).
- Backend test assertions run primarily against SQLite in-memory, supplemented by direct SQL Server 2022 migration, index, and Docker Compose E2E checks; standalone code-coverage reporting (e.g., Coverlet) and UI screenshots were not added.
- Trivy/Docker Hub vulnerability remediation noted during container build: `dotnet restore` reported `NU1903` advisories on transitive `Microsoft.Bcl.Cryptography` (`10.0.2`) / `System.Text.Json` (`11.0.0`) packages.
