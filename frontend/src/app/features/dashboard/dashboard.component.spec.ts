import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiErrorInterceptor } from '../../core/interceptors/api-error.interceptor';
import { DashboardComponent } from './dashboard.component';

describe('DashboardComponent', () => {
  let fixture: ComponentFixture<DashboardComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting()
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(DashboardComponent);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads and renders summary metrics, project progress, analytics, and recent activity', () => {
    httpMock.expectOne('/api/dashboard/summary').flush({
      totalProjects: 3,
      activeProjects: 2,
      totalTasks: 8,
      completedTasks: 4,
      pendingTasks: 4,
      overdueTasks: 1
    });

    httpMock.expectOne('/api/dashboard/project-progress').flush([
      {
        projectId: 11,
        projectName: 'Analytics Rollout',
        totalTasks: 5,
        completedTasks: 3,
        completionPercentage: 60
      },
      {
        projectId: 12,
        projectName: 'Empty Workspace',
        totalTasks: 0,
        completedTasks: 0,
        completionPercentage: 0
      }
    ]);

    httpMock.expectOne('/api/dashboard/task-statistics').flush({
      byStatus: [
        { key: 'ToDo', label: 'To Do', count: 2 },
        { key: 'InProgress', label: 'In Progress', count: 1 },
        { key: 'InReview', label: 'In Review', count: 1 },
        { key: 'Completed', label: 'Completed', count: 4 }
      ],
      byPriority: [
        { key: 'Low', label: 'Low', count: 1 },
        { key: 'Medium', label: 'Medium', count: 3 },
        { key: 'High', label: 'High', count: 3 },
        { key: 'Critical', label: 'Critical', count: 1 }
      ]
    });

    httpMock.expectOne('/api/dashboard/recent-activity?limit=10').flush([
      {
        id: 1,
        projectId: 11,
        projectName: 'Analytics Rollout',
        userId: 2,
        actorName: 'Alice Manager',
        action: 'TaskCreated',
        description: 'Created task "Wire charts".',
        createdAt: '2026-12-10T10:30:00Z'
      }
    ]);

    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Total Projects');
    expect(text).toContain('Analytics Rollout');
    expect(text).toContain('60%');
    expect(text).toContain('3 / 5 tasks');
    expect(text).toContain('Alice Manager');
    expect(text).toContain('Created task "Wire charts".');
  });

  it('displays empty and error states gracefully when endpoints fail or return empty data', () => {
    httpMock
      .expectOne('/api/dashboard/summary')
      .flush({ detail: 'Summary failed.' }, { status: 500, statusText: 'Server Error' });
    httpMock.expectOne('/api/dashboard/project-progress').flush([]);
    httpMock.expectOne('/api/dashboard/task-statistics').flush({
      byStatus: [
        { key: 'ToDo', label: 'To Do', count: 0 },
        { key: 'InProgress', label: 'In Progress', count: 0 },
        { key: 'InReview', label: 'In Review', count: 0 },
        { key: 'Completed', label: 'Completed', count: 0 }
      ],
      byPriority: [
        { key: 'Low', label: 'Low', count: 0 },
        { key: 'Medium', label: 'Medium', count: 0 },
        { key: 'High', label: 'High', count: 0 },
        { key: 'Critical', label: 'Critical', count: 0 }
      ]
    });
    httpMock.expectOne('/api/dashboard/recent-activity?limit=10').flush([]);

    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Failed to load summary metrics');
    expect(text).toContain('No accessible projects found.');
    expect(text).toContain('No tasks in your accessible projects yet.');
    expect(text).toContain('No recent workspace activity recorded yet.');
  });
});
