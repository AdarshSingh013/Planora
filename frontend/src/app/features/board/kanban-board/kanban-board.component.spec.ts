import { CdkDragDrop } from '@angular/cdk/drag-drop';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { apiErrorInterceptor } from '../../../core/interceptors/api-error.interceptor';
import { ProjectBoardCard, ProjectBoardColumn } from '../../../core/models/board.models';
import { KanbanBoardComponent } from './kanban-board.component';

describe('KanbanBoardComponent', () => {
  let fixture: ComponentFixture<KanbanBoardComponent>;
  let component: KanbanBoardComponent;
  let httpMock: HttpTestingController;

  const sampleCard: ProjectBoardCard = {
    id: 50,
    title: 'Draggable Task',
    assignedTo: 7,
    assigneeName: 'Dev Member',
    priority: 'High',
    status: 'ToDo',
    dueDate: '2026-12-20',
    isOverdue: false,
    canChangeStatus: true
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [KanbanBoardComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '9' })
            }
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(KanbanBoardComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    httpMock.expectOne('/api/projects?page=1&pageSize=100').flush({
      items: [{ id: 9, projectName: 'Kanban Project', managerId: 1 }],
      page: 1,
      pageSize: 100,
      totalCount: 1
    });

    httpMock.expectOne('/api/projects/9/board').flush({
      projectId: 9,
      projectName: 'Kanban Project',
      canManage: true,
      columns: [
        { status: 'ToDo', label: 'To Do', tasks: [sampleCard] },
        { status: 'InProgress', label: 'In Progress', tasks: [] },
        { status: 'InReview', label: 'In Review', tasks: [] },
        { status: 'Completed', label: 'Completed', tasks: [] }
      ]
    });

    httpMock.expectOne('/api/projects/9/members').flush([
      { userId: 7, fullName: 'Dev Member', email: 'dev@taskflow.local', role: 'TeamMember', isManager: false }
    ]);

    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('optimistically moves card and rolls back to original column when status update fails', () => {
    const internal = component as unknown as {
      columns: () => ProjectBoardColumn[];
      visibleColumns: () => ProjectBoardColumn[];
      errorMessage: () => string | null;
      onAssigneeFilterChange: (v: string) => void;
      onCardDrop: (e: CdkDragDrop<ProjectBoardCard[]>, target: ProjectBoardColumn) => void;
    };

    const cols = internal.columns();
    const dropEvent = {
      previousContainer: { id: 'ToDo', data: cols[0].tasks },
      container: { id: 'InProgress', data: cols[1].tasks },
      previousIndex: 0,
      currentIndex: 0,
      item: { data: sampleCard }
    } as unknown as CdkDragDrop<ProjectBoardCard[]>;

    internal.onCardDrop(dropEvent, cols[1]);

    // Optimistically moved to InProgress before HTTP response arrives
    expect(internal.columns()[0].tasks.length).toBe(0);
    expect(internal.columns()[1].tasks.length).toBe(1);

    const req = httpMock.expectOne('/api/tasks/50/status');
    expect(req.request.method).toBe('PATCH');
    req.flush(
      { title: 'Forbidden', detail: 'Not allowed.' },
      { status: 403, statusText: 'Forbidden' }
    );

    // Rolled back to ToDo + clear error message shown
    expect(internal.columns()[0].tasks.length).toBe(1);
    expect(internal.columns()[0].tasks[0].status).toBe('ToDo');
    expect(internal.columns()[1].tasks.length).toBe(0);
    expect(internal.errorMessage()).toContain('Not allowed.');

    // Assignee filter works
    internal.onAssigneeFilterChange('UNASSIGNED');
    expect(internal.visibleColumns()[0].tasks.length).toBe(0);
    internal.onAssigneeFilterChange('7');
    expect(internal.visibleColumns()[0].tasks.length).toBe(1);
  });
});
