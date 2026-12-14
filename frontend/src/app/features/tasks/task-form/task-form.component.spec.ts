import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { TaskFormComponent } from './task-form.component';

describe('TaskFormComponent', () => {
  let fixture: ComponentFixture<TaskFormComponent>;
  let component: TaskFormComponent;
  let httpMock: HttpTestingController;
  let authService: AuthService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TaskFormComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    authService = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('filters manageable projects for ProjectManager and loads project members for assignee', () => {
    authService.currentUser.set({
      id: 10,
      fullName: 'PM Ten',
      email: 'pm10@taskflow.local',
      role: 'ProjectManager',
      isActive: true,
      createdAt: '2026-12-10T00:00:00Z'
    });

    fixture = TestBed.createComponent(TaskFormComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    const projectsReq = httpMock.expectOne('/api/projects?page=1&pageSize=100');
    projectsReq.flush({
      items: [
        { id: 1, projectName: 'Managed By Me', managerId: 10 },
        { id: 2, projectName: 'Joined Only', managerId: 99 }
      ],
      page: 1,
      pageSize: 100,
      totalCount: 2
    });

    const membersReq = httpMock.expectOne('/api/projects/1/members');
    membersReq.flush([
      { userId: 10, fullName: 'PM Ten', email: 'pm10@taskflow.local', role: 'ProjectManager', isManager: true },
      { userId: 20, fullName: 'Dev Member', email: 'dev@taskflow.local', role: 'TeamMember', isManager: false }
    ]);

    fixture.detectChanges();

    const html = fixture.nativeElement as HTMLElement;
    const projectSelect = html.querySelector('#taskProjectId') as HTMLSelectElement;
    const assigneeSelect = html.querySelector('#taskAssignee') as HTMLSelectElement;

    // Select placeholder + 1 manageable project
    expect(projectSelect.options.length).toBe(2);
    expect(projectSelect.options[1].textContent).toContain('Managed By Me');

    // Unassigned + 2 project members
    expect(assigneeSelect.options.length).toBe(3);

    const form = (component as unknown as {
      form: { invalid: boolean; controls: { title: { setValue: (v: string) => void } } };
    }).form;

    expect(form.invalid).toBe(true);
    form.controls.title.setValue('Valid Task Title');
    expect(form.invalid).toBe(false);
  });
});
