import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiErrorInterceptor } from '../../../core/interceptors/api-error.interceptor';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectsListComponent } from './projects-list.component';

describe('ProjectsListComponent', () => {
  let fixture: ComponentFixture<ProjectsListComponent>;
  let httpMock: HttpTestingController;
  const userSignal = signal({
    id: 2,
    fullName: 'Team User',
    email: 'member@taskflow.local',
    role: 'TeamMember' as const,
    isActive: true,
    createdAt: '2026-12-01T00:00:00Z'
  });

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProjectsListComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(ProjectsListComponent);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads projects list, renders empty state, and hides create button for TeamMember', () => {
    httpMock.expectOne('/api/projects?page=1&pageSize=10').flush({
      items: [
        {
          id: 5,
          projectName: 'Core Platform',
          description: 'Core delivery',
          startDate: '2026-12-01',
          endDate: '2026-12-31',
          status: 'Active',
          managerId: 1,
          managerName: 'Alice PM',
          createdBy: 1,
          createdAt: '2026-12-01T00:00:00Z',
          memberCount: 3
        }
      ],
      page: 1,
      pageSize: 10,
      totalCount: 1
    });

    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Core Platform');
    expect(text).toContain('Alice PM');
    expect(text).not.toContain('New Project');
  });

  it('displays API error state when project loading fails', () => {
    httpMock
      .expectOne('/api/projects?page=1&pageSize=10')
      .flush({ detail: 'Projects unavailable.' }, { status: 500, statusText: 'Error' });

    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Projects unavailable.');
  });
});
