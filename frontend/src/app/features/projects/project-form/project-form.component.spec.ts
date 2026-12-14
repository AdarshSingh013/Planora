import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { ProjectFormComponent } from './project-form.component';

describe('ProjectFormComponent', () => {
  let fixture: ComponentFixture<ProjectFormComponent>;
  let component: ProjectFormComponent;
  let httpMock: HttpTestingController;
  let authService: AuthService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProjectFormComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    authService = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('hides manager selection for ProjectManager and validates date range', () => {
    authService.currentUser.set({
      id: 2,
      fullName: 'PM User',
      email: 'pm@taskflow.local',
      role: 'ProjectManager',
      isActive: true,
      createdAt: '2026-12-09T00:00:00Z'
    });

    fixture = TestBed.createComponent(ProjectFormComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    const html = fixture.nativeElement as HTMLElement;
    expect(html.querySelector('#managerId')).toBeNull();

    const form = (component as unknown as {
      form: {
        invalid: boolean;
        hasError: (err: string) => boolean;
        patchValue: (v: Record<string, unknown>) => void;
      };
    }).form;

    form.patchValue({
      projectName: 'Phase 3 Project',
      description: 'Desc',
      startDate: '2026-12-20',
      endDate: '2026-12-10',
      status: 'Planning'
    });

    expect(form.invalid).toBe(true);
    expect(form.hasError('invalidDateRange')).toBe(true);

    form.patchValue({ endDate: '2026-12-25' });
    expect(form.invalid).toBe(false);
  });

  it('shows manager selector for Admin and loads eligible managers', () => {
    authService.currentUser.set({
      id: 1,
      fullName: 'Admin User',
      email: 'admin@taskflow.local',
      role: 'Admin',
      isActive: true,
      createdAt: '2026-12-09T00:00:00Z'
    });

    fixture = TestBed.createComponent(ProjectFormComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    const req = httpMock.expectOne('/api/users?page=1&pageSize=100');
    req.flush({
      items: [
        { id: 1, fullName: 'Admin User', email: 'admin@taskflow.local', role: 'Admin', isActive: true },
        { id: 2, fullName: 'PM User', email: 'pm@taskflow.local', role: 'ProjectManager', isActive: true },
        { id: 3, fullName: 'Member User', email: 'm@taskflow.local', role: 'TeamMember', isActive: true }
      ],
      page: 1,
      pageSize: 100,
      totalCount: 3
    });
    fixture.detectChanges();

    const html = fixture.nativeElement as HTMLElement;
    const select = html.querySelector('#managerId') as HTMLSelectElement | null;
    expect(select).not.toBeNull();
    expect(select?.options.length).toBe(2);
  });
});
