# TaskFlow: Product Requirements Document

| | |
|---|---|
| Version | 1.1 |
| Type | Full-stack web application |
| Duration | 4 days |
| Difficulty | Basic to medium |
| Purpose | Portfolio, resume, technical demonstration |
| Companion | [architecture.md](architecture.md) (design, database, API) |

## 1. Overview

TaskFlow is a web platform where individuals and small teams organise projects, assign work, track progress and deadlines, and see productivity in one dashboard.

**Problem.** Small teams struggle to manage several projects at once, track task progress and deadlines, assign responsibility, monitor productivity and keep discussion attached to the task it concerns.

**Solution.** A responsive web app with projects, tasks, a Kanban board, task comments, notifications and analytics.

## 2. Goals

1. A complete, working full-stack application.
2. Secure authentication and role-based authorization.
3. Project and task management with team assignment and collaboration.
4. An interactive Kanban board and productivity analytics.
5. Good engineering practice: tests, logging, error handling.
6. Runs with Docker and is checked by CI.

## 3. Users and permissions

Each user has one global role: **Admin**, **Project Manager (PM)** or **Team Member**.

| Action | Admin | PM | Member |
|---|---|---|---|
| Manage users, roles and access | Yes | No | No |
| View projects | All | Managed or joined | Joined |
| Create project | Yes | Yes | No |
| Edit or delete project, manage members | Yes | Managed only | No |
| Assign a project's manager | Yes | No (creator is manager) | No |
| Create, edit, delete, assign tasks | Yes | Managed projects | No |
| Change task status | Yes | Managed projects | Own assigned tasks |
| View tasks and comment | Yes | Accessible projects | Joined projects |

Rules:

- Self-registration always creates a **Team Member**. Only an Admin can change roles.
- The first Admin is seeded from environment variables.
- A deactivated user cannot log in or use an existing token.

## 4. Functional requirements

**P0** = must ship. **P1** = ship if P0 is done and tested.

### 4.1 Authentication (P0)

- Register, log in, log out.
- JWT authentication and secure password hashing.
- Role-based authorization and protected routes.
- View and edit own profile (name, password).

### 4.2 User administration (P0, minimal)

- List and search users.
- Change a user's role; activate or deactivate access.

### 4.3 Projects (P0)

- Create, view, update, delete.
- Fields: name, description, start date, end date, status, manager, created by, created at.
- Statuses: Planning, Active, Completed, On Hold.
- Add and remove members.
- Show completion percentage.

### 4.4 Tasks (P0)

- Create, view, update, delete, assign.
- Fields: title, description, project, assignee (optional), created by, priority, status, due date, created at, updated at.
- Priorities: Low, Medium, High, Critical.
- Statuses: To Do, In Progress, In Review, Completed.

### 4.5 Kanban board (P0)

- One board per project, four columns matching the task statuses.
- Cards show title, assignee, priority and deadline.
- Drag and drop updates status. If the save fails, the card moves back and an error appears.
- Filter by assignee. Clicking a card opens task details.

### 4.6 Collaboration (P0)

- View project members.
- Add and view task comments (comment, author, time).
- Show who a task is assigned to.

### 4.7 Search and filtering (P0)

- Projects by name and status.
- Tasks by title, status, priority, assignee, project and deadline range.
- Filtering happens on the server (query parameters and LINQ), with pagination.

### 4.8 Dashboard and analytics

Results include only data the user is allowed to see.

- **P0:** total and active projects; total, completed, pending and overdue tasks; project completion progress.
- **P1:** charts for tasks by status and priority; recent activity feed.

### 4.9 Notifications (P1)

- In-app only, for: new assignment, status change, new comment, deadline reminder (due today or tomorrow, once per due date).
- Notification panel with unread count and mark as read.
- Users are not notified about their own actions.

## 5. Business rules

| Term | Definition |
|---|---|
| Pending task | Any task not Completed |
| Overdue task | Due date before today (UTC) and not Completed |
| Completion % | Completed tasks ÷ total tasks × 100; 0 if there are no tasks |
| Active project | Status is Active |

- A task's assignee must be a member of its project.
- A project's manager is automatically a member and cannot be removed without being replaced.
- Removing a member unassigns their unfinished tasks in that project.
- End date cannot be before start date.
- Any status can move to any other status.
- Deleting a project deletes its tasks and comments, after a confirmation.

## 6. Non-functional requirements

- **Security:** hashed passwords, validated input, authorization on every endpoint, no secrets in source code, parameterised queries through EF Core, rate limit on login and registration.
- **Performance:** async I/O, paginated lists, efficient queries. Target: typical API responses under 500 ms locally with demo data.
- **Reliability:** central exception handling, one error format, structured logs.
- **Usability:** responsive from 360 px wide, consistent components, clear validation messages, loading and empty states.

## 7. Screens

1. Login
2. Registration
3. Dashboard
4. Projects list
5. Project details (with members)
6. Create or edit project
7. Task list
8. Kanban board
9. Task details (with comments)
10. Team / user management
11. Notifications panel
12. Profile

Style: clean SaaS dashboard with sidebar navigation, summary cards, clear priority indicators and simple forms and tables.

## 8. Testing

- xUnit and Moq, focused on service-layer business logic.
- Cover: registration validation, login, project create and update, task create, assign and status change, unauthorized access, invalid input, filtering.
- At least 60% line coverage of the services.

## 9. Delivery plan

Authentication moves to Day 1 because every later feature depends on it. Tests are written each day, not saved for the end.

| Day | Work | Done when |
|---|---|---|
| 1 | Solution setup, database, migrations, JWT and roles, project and task APIs, Swagger, error handling, logging, first tests | Protected APIs work against SQL Server |
| 2 | Angular app, auth screens, guards and interceptor, layout, projects and tasks pages | A user can log in and manage projects and tasks |
| 3 | Kanban, members, assignment, comments, filtering, dashboard, user admin | All P0 features work end to end |
| 4 | P1 features, responsive polish, remaining tests, Docker Compose, GitHub Actions, README, screenshots | A fresh clone starts from the README |

**If time runs short, cut in this order:** deadline reminders, other notifications, activity feed, charts. Do not cut authorization or tests.

Four days is tight for this scope. Treat P0 as the real commitment.

## 10. Out of scope for v1

Real-time chat, email or SMS, payments, microservices, AI recommendations, report exports, multi-tenancy, complex workflows, refresh tokens, password reset.

## 11. Acceptance criteria

- [ ] Users can register and log in securely.
- [ ] Role-based access matches the table in section 3.
- [ ] Users with permission can create and manage projects and tasks.
- [ ] Project managers can assign tasks.
- [ ] Team members can update the status of their tasks.
- [ ] The Kanban board shows correct statuses and keeps them after refresh.
- [ ] Users can comment on tasks.
- [ ] Dashboard numbers match the database.
- [ ] Search and filtering return correct results.
- [ ] Validation and exception handling work.
- [ ] Frontend and backend communicate successfully.
- [ ] Core backend tests pass.
- [ ] The app starts by following the documented instructions.

## 12. Future enhancements

SignalR notifications, AI task prioritisation and project summaries, calendar integration, email, file attachments, team performance analytics, Azure deployment, microservices if scale demands it.

## 13. Changes from version 1.0

- Added a permission table and business rules.
- Added user administration, profile editing and the supporting APIs.
- Locked self-registration to Team Member.
- Added priorities (P0/P1) and a cut order.
- Moved authentication to Day 1.
- Upgraded to .NET 10, because .NET 8 support ended on 10 November 2026.
