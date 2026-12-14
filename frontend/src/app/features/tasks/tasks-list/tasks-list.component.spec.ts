import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { apiErrorInterceptor } from '../../../core/interceptors/api-error.interceptor';
import { AuthService } from '../../../core/services/auth.service';
import { TasksListComponent } from './tasks-list.component';

describe('TasksListComponent', () => {
  let fixture: ComponentFixture<TasksListComponent>;
  let httpMock: HttpTestingController;
  const userSignal = signal({
    id: 1,
    fullName: 'Alice PM',
    email: 'pm@taskflow.local',
    role: 'ProjectManager' as const,
    isActive: true,
    createdAt: '2026-12-01T00:00:00Z'
  });

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TasksListComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal
          }
        },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              queryParamMap: convertToParamMap({})
            }
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(TasksListComponent);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads accessible tasks, filter metadata, and shows Create Task for PM', () => {
    httpMock.expectOne('/api/projects?page=1&pageSize=100').flush({
      items: [{ id: 10, projectName: 'Alpha', managerId: 1 }],
      page: 1,
      pageSize: 100,
      totalCount: 1
    });

    httpMock.expectOne('/api/users?page=1&pageSize=100').flush({
      items: [{ id: 2, fullName: 'Bob Dev', email: 'bob@taskflow.local', role: 'TeamMember', isActive: true }],
      page: 1,
      pageSize: 100,
      totalCount: 1
    });

    httpMock.expectOne('/api/tasks?page=1&pageSize=10').flush({
      items: [
        {
          id: 99,
          title: 'Deploy Containers',
          description: 'Docker setup',
          projectId: 10,
          projectName: 'Alpha',
          assignedTo: 2,
          assigneeName: 'Bob Dev',
          createdBy: 1,
          createdByName: 'Alice PM',
          priority: 'High',
          status: 'InProgress',
          dueDate: '2026-12-20',
          isOverdue: false,
          createdAt: '2026-12-10T00:00:00Z',
          updatedAt: '2026-12-10T00:00:00Z'
        }
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1
    });

    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Deploy Containers');
    expect(text).toContain('Bob Dev');
    expect(text).toContain('New Task');
  });
});
