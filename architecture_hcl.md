# TaskFlow: Architecture

Companion to [prd.md](prd.md).

## 1. System context

```mermaid
flowchart LR
    U[Browser] -->|HTTP| W[Nginx<br/>Angular SPA]
    W -->|/api proxy| A[ASP.NET Core API]
    A -->|EF Core| D[(SQL Server)]
```

A modular monolith: one SPA, one API, one database. Nginx serves the SPA and proxies `/api`, so the deployed app needs no CORS. In development, use the Angular dev-server proxy.

## 2. Technology

| Area | Choice |
|---|---|
| Frontend | Angular 22, TypeScript, standalone components, RxJS, Reactive Forms, Router |
| UI | Bootstrap 5, Angular CDK (drag and drop), ng2-charts (Chart.js) |
| Backend | .NET 10 (LTS), ASP.NET Core Web API, EF Core 10, LINQ |
| Database | SQL Server 2022 |
| Auth | JWT bearer, `PasswordHasher<T>` |
| Validation | Data annotations on DTOs, business rules in services |
| Logging | Serilog (console and rolling file) |
| API docs | Built-in OpenAPI document with Swagger UI |
| Testing | xUnit, Moq, SQLite in-memory |
| DevOps | Docker, Docker Compose, GitHub Actions |

Check that third-party packages support these versions before pinning them.

## 3. Repository layout

```
taskflow/
├── backend/
│   ├── TaskFlow.Api/
│   │   ├── Controllers/
│   │   ├── Services/          # interfaces + implementations
│   │   ├── Dtos/
│   │   ├── Entities/
│   │   ├── Data/              # DbContext, configurations, migrations, seed
│   │   ├── Middleware/
│   │   ├── Background/        # deadline reminder service
│   │   └── Program.cs
│   ├── TaskFlow.Tests/
│   └── Dockerfile
├── frontend/
│   ├── src/app/
│   │   ├── core/              # auth, guards, interceptors, API services, models
│   │   ├── shared/            # reusable UI
│   │   ├── layout/            # sidebar, topbar, notification panel
│   │   └── features/          # auth, dashboard, projects, tasks, board, users, profile
│   ├── nginx.conf
│   └── Dockerfile
├── docs/                      # prd.md, architecture.md, screenshots
├── .github/workflows/ci.yml
├── docker-compose.yml
├── .env.example
└── README.md
```

## 4. Backend design

**Flow:** Controller → Service → `DbContext` → SQL Server.

| Layer | Responsibility |
|---|---|
| Controllers | Routing, model binding, status codes. No business logic |
| Services | Business rules, resource authorization, DTO mapping |
| Data | EF Core configuration and migrations |
| Middleware | Exception handling, request logging |

Decisions:

- **No repository layer.** `DbContext` already provides repository and unit-of-work behaviour. Add one only if a query needs reuse that a service cannot give.
- **One project, not four.** Folders give enough separation at this size.
- **Naming:** use `TaskItem`, `TaskItemStatus` and `TaskPriority` to avoid clashes with `System.Threading.Tasks`.
- **Testability:** inject `ICurrentUser` and `TimeProvider`.
- **Reads:** use `AsNoTracking()` and project straight to DTOs.

## 5. Security

**Authentication**

- Login returns a JWT (60 minutes) with user id and role. No refresh token in v1.
- On each request the API confirms the user is still active and reads the current role from the database, so deactivation and role changes apply immediately.
- Logout removes the token on the client. A copied token stays valid until it expires or the user is deactivated.
- The SPA keeps the token in `sessionStorage`. This is simple but readable by injected script, so never render unsanitised HTML and set a Content Security Policy in Nginx.

**Authorization, in two levels**

1. Role: `[Authorize(Roles = "...")]` on endpoints.
2. Resource: a `ProjectAccessService` checks manager, member or assignee for every project, task and comment operation. List queries are filtered by the same rule.

Return **404** when the user cannot see a resource, and **403** when they can see it but may not perform the action.

Angular route guards improve the experience only. The API is the security boundary.

**Other:** rate limiting on auth endpoints, secrets from environment variables or user-secrets, DTOs only (no entity binding).

## 6. Database

```mermaid
erDiagram
    Users ||--o{ Projects : manages
    Users ||--o{ ProjectMembers : joins
    Projects ||--o{ ProjectMembers : has
    Projects ||--o{ Tasks : contains
    Users |o--o{ Tasks : assigned
    Tasks ||--o{ Comments : has
    Users ||--o{ Comments : writes
    Users ||--o{ Notifications : receives
    Projects ||--o{ ActivityLogs : records
```

| Table | Columns |
|---|---|
| Users | Id, FullName, Email, PasswordHash, Role, IsActive, CreatedAt |
| Projects | Id, ProjectName, Description, StartDate, EndDate, Status, ManagerId, CreatedBy, CreatedAt |
| ProjectMembers | Id, ProjectId, UserId, JoinedAt |
| Tasks | Id, Title, Description, ProjectId, AssignedTo (null), CreatedBy, Priority, Status, DueDate (null), CreatedAt, UpdatedAt |
| Comments | Id, TaskId, UserId, Message, CreatedAt |
| Notifications | Id, UserId, TaskId (null), Message, Type, IsRead, ReminderForDate (null), CreatedAt |
| ActivityLogs | Id, ProjectId, UserId, Action, Description, CreatedAt |

**Constraints**

- Unique: `Users.Email`, `ProjectMembers(ProjectId, UserId)`.
- Filtered unique: `Notifications(UserId, TaskId, ReminderForDate)` where `ReminderForDate IS NOT NULL`, to prevent duplicate reminders.
- Check: `Projects.EndDate >= StartDate`.

**Indexes:** `Tasks(ProjectId, Status)`, `Tasks(AssignedTo, Status)`, `Tasks(DueDate)`, `Notifications(UserId, IsRead)`, `ActivityLogs(ProjectId, CreatedAt)`.

**Delete behaviour**

- Project → members, tasks, comments, activity: cascade.
- Task → notifications: cascade.
- All foreign keys to `Users`: restrict. Users are deactivated, never deleted. This also avoids SQL Server's multiple-cascade-path error.

Store timestamps as UTC. Store start, end and due dates as `date`. Store enums as strings.

## 7. API

Base path `/api`. All endpoints need a token except register and login.

| Method | Path | Access |
|---|---|---|
| POST | `/auth/register` | Public |
| POST | `/auth/login` | Public |
| GET, PUT | `/auth/me` | Signed in |
| PUT | `/auth/me/password` | Signed in |
| GET | `/users` | Admin; PM gets active users' id, name, email |
| PATCH | `/users/{id}/role` | Admin |
| PATCH | `/users/{id}/status` | Admin |
| GET | `/projects` | Signed in (filtered) |
| GET | `/projects/{id}` | Member |
| POST | `/projects` | Admin, PM |
| PUT, DELETE | `/projects/{id}` | Admin, managing PM |
| GET | `/projects/{id}/members` | Member |
| POST | `/projects/{id}/members` | Admin, managing PM |
| DELETE | `/projects/{id}/members/{userId}` | Admin, managing PM |
| GET | `/projects/{id}/board` | Member |
| GET | `/tasks` | Signed in (filtered) |
| GET | `/tasks/{id}` | Member |
| POST | `/tasks` | Admin, managing PM |
| PUT, DELETE | `/tasks/{id}` | Admin, managing PM |
| PATCH | `/tasks/{id}/status` | Admin, managing PM, assignee |
| PATCH | `/tasks/{id}/assign` | Admin, managing PM |
| GET, POST | `/tasks/{id}/comments` | Member |
| GET | `/dashboard/summary` | Signed in |
| GET | `/dashboard/task-statistics` | Signed in |
| GET | `/dashboard/project-progress` | Signed in |
| GET | `/dashboard/recent-activity` | Signed in |
| GET | `/notifications` | Own only |
| PATCH | `/notifications/{id}/read` | Own only |

"Member" includes the managing PM and Admin. Only an Admin may set or change `managerId` in `POST` or `PUT /projects`; for a PM creator it defaults to themselves.

**Lists**

```
GET /tasks?search=&projectId=&status=&priority=&assignedTo=&dueFrom=&dueTo=&page=1&pageSize=20
GET /projects?search=&status=&page=1&pageSize=20
```

Maximum `pageSize` is 100. Response: `{ items, page, pageSize, totalCount }`. The board endpoint returns lightweight cards for one project without paging.

**Errors** use Problem Details:

```json
{
  "title": "Validation failed",
  "status": 400,
  "errors": { "dueDate": ["Invalid date."] },
  "traceId": "..."
}
```

Codes: 200, 201, 204, 400, 401, 403, 404, 409 (duplicate), 429, 500. Never return stack traces.

## 8. Frontend design

- Lazy-loaded feature routes.
- `authGuard` and `roleGuard` protect routes.
- `authInterceptor` attaches the token. `errorInterceptor` handles 401 (log out) and shows messages for other errors.
- API services return Observables. Use signals for local view state; no state library.
- Board: CDK drag and drop with an optimistic update and rollback on failure. Concurrent edits are last-write-wins in v1.
- Notifications: poll every 60 seconds.

## 9. Key flow: moving a card

```mermaid
sequenceDiagram
    participant B as Board
    participant A as API
    participant S as TaskService
    participant D as SQL Server
    B->>B: Move card (optimistic)
    B->>A: PATCH /tasks/{id}/status
    A->>S: ChangeStatus
    S->>S: Check access
    S->>D: Update task, add activity and notification
    D-->>S: Saved
    S-->>A: Updated task
    A-->>B: 200 OK
    Note over B: On error, move card back
```

The task, activity and notification are saved in one `SaveChangesAsync` call, so they succeed or fail together.

## 10. Background work

A `BackgroundService` runs hourly, finds unfinished assigned tasks due today or tomorrow (UTC), and creates one reminder per user, task and due date.

## 11. Testing

- Service tests against SQLite in-memory, with Moq for `ICurrentUser` and notification interfaces and a fixed `TimeProvider`.
- SQLite differs from SQL Server, so verify migrations and filtered queries against the real database too.
- Collect coverage with Coverlet.
- Run one manual end-to-end pass per role before release.

## 12. Deployment and CI

**Docker Compose services**

| Service | Contents | Notes |
|---|---|---|
| `db` | SQL Server 2022 | Named volume, health check |
| `api` | ASP.NET Core | Waits for healthy `db` |
| `web` | Nginx + Angular build | Only public port |

`.env` holds the database password, JWT signing key and seed admin credentials. Commit `.env.example` only. For the demo, the API applies migrations at startup; a production system should run them as a separate step.

**GitHub Actions (on push and pull request):** restore, build and test the backend; install and build the frontend; build Docker images.

## 13. Logging

Serilog request logging with a trace id. Log failed logins, authorization failures and unhandled exceptions. Never log passwords or tokens.
