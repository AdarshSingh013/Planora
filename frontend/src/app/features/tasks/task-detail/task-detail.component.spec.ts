import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { apiErrorInterceptor } from '../../../core/interceptors/api-error.interceptor';
import { TaskDetailComponent } from './task-detail.component';

describe('TaskDetailComponent', () => {
  let fixture: ComponentFixture<TaskDetailComponent>;
  let component: TaskDetailComponent;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TaskDetailComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '12' })
            }
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(TaskDetailComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    httpMock.expectOne('/api/tasks/12').flush({
      id: 12,
      title: 'Verify Comments',
      description: 'Task body',
      projectId: 3,
      projectName: 'Alpha',
      assignedTo: 5,
      assigneeName: 'Member One',
      createdBy: 1,
      createdByName: 'Admin',
      priority: 'High',
      status: 'ToDo',
      dueDate: null,
      isOverdue: false,
      createdAt: '2026-12-10T10:00:00Z',
      updatedAt: '2026-12-10T10:00:00Z',
      canManage: false,
      canChangeStatus: true
    });

    httpMock.expectOne('/api/tasks/12/comments').flush([
      {
        id: 100,
        taskId: 12,
        userId: 1,
        authorName: 'Admin',
        message: 'Initial comment',
        createdAt: '2026-12-10T10:05:00Z'
      }
    ]);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads comments, rejects whitespace comments, and appends submitted comments', () => {
    const internal = component as unknown as {
      comments: () => { message: string }[];
      commentForm: { invalid: boolean; controls: { message: { setValue: (v: string) => void } } };
      onAddComment: () => void;
    };

    expect(internal.comments().length).toBe(1);
    expect(internal.comments()[0].message).toBe('Initial comment');

    internal.commentForm.controls.message.setValue('   ');
    expect(internal.commentForm.invalid).toBe(true);
    internal.onAddComment();
    httpMock.expectNone('/api/tasks/12/comments');

    internal.commentForm.controls.message.setValue('New collaboration note');
    expect(internal.commentForm.invalid).toBe(false);
    internal.onAddComment();

    const postReq = httpMock.expectOne('/api/tasks/12/comments');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual({ message: 'New collaboration note' });
    postReq.flush({
      id: 101,
      taskId: 12,
      userId: 5,
      authorName: 'Member One',
      message: 'New collaboration note',
      createdAt: '2026-12-10T10:06:00Z'
    });

    expect(internal.comments().length).toBe(2);
    expect(internal.comments()[1].message).toBe('New collaboration note');
  });
});
