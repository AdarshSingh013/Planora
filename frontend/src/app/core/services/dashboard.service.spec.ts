import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DashboardService } from './dashboard.service';

describe('DashboardService', () => {
  let service: DashboardService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(DashboardService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests summary, project progress, task statistics, and recent activity endpoints', () => {
    service.getSummary().subscribe((summary) => {
      expect(summary.totalProjects).toBe(2);
      expect(summary.overdueTasks).toBe(1);
    });
    httpMock.expectOne('/api/dashboard/summary').flush({
      totalProjects: 2,
      activeProjects: 1,
      totalTasks: 5,
      completedTasks: 2,
      pendingTasks: 3,
      overdueTasks: 1
    });

    service.getProjectProgress().subscribe((items) => {
      expect(items.length).toBe(1);
      expect(items[0].completionPercentage).toBe(50);
    });
    httpMock.expectOne('/api/dashboard/project-progress').flush([
      {
        projectId: 1,
        projectName: 'Alpha',
        totalTasks: 4,
        completedTasks: 2,
        completionPercentage: 50
      }
    ]);

    service.getTaskStatistics().subscribe((stats) => {
      expect(stats.byStatus.length).toBe(4);
      expect(stats.byPriority.length).toBe(4);
    });
    httpMock.expectOne('/api/dashboard/task-statistics').flush({
      byStatus: [
        { key: 'ToDo', label: 'To Do', count: 2 },
        { key: 'InProgress', label: 'In Progress', count: 1 },
        { key: 'InReview', label: 'In Review', count: 0 },
        { key: 'Completed', label: 'Completed', count: 2 }
      ],
      byPriority: [
        { key: 'Low', label: 'Low', count: 1 },
        { key: 'Medium', label: 'Medium', count: 2 },
        { key: 'High', label: 'High', count: 1 },
        { key: 'Critical', label: 'Critical', count: 1 }
      ]
    });

    service.getRecentActivity(15).subscribe((feed) => {
      expect(feed.length).toBe(1);
      expect(feed[0].action).toBe('TaskCreated');
    });
    httpMock.expectOne('/api/dashboard/recent-activity?limit=15').flush([
      {
        id: 9,
        projectId: 1,
        projectName: 'Alpha',
        userId: 3,
        actorName: 'Alice PM',
        action: 'TaskCreated',
        description: 'Created task "Build UI".',
        createdAt: '2026-12-10T12:00:00Z'
      }
    ]);
  });
});
