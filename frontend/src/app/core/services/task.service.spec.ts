import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TaskService } from './task.service';

describe('TaskService', () => {
  let service: TaskService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(TaskService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('passes search, filters, and pagination to GET /api/tasks', () => {
    service
      .getTasks({
        search: 'auth',
        projectId: 3,
        status: 'InProgress',
        priority: 'High',
        assignedTo: 7,
        dueFrom: '2026-12-01',
        dueTo: '2026-12-31',
        page: 2,
        pageSize: 10
      })
      .subscribe();

    const req = httpMock.expectOne(
      '/api/tasks?page=2&pageSize=10&search=auth&projectId=3&status=InProgress&priority=High&assignedTo=7&dueFrom=2026-12-01&dueTo=2026-12-31'
    );
    expect(req.request.method).toBe('GET');
    req.flush({ items: [], page: 2, pageSize: 10, totalCount: 0 });
  });

  it('calls PATCH /api/tasks/{id}/status for status updates', () => {
    service.updateTaskStatus(9, 'Completed').subscribe();

    const req = httpMock.expectOne('/api/tasks/9/status');
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ status: 'Completed' });
    req.flush({});
  });
});
