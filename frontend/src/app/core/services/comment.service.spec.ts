import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CommentService } from './comment.service';

describe('CommentService', () => {
  let service: CommentService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(CommentService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('fetches and posts comments for a task', () => {
    service.getComments(4).subscribe((comments) => {
      expect(comments.length).toBe(1);
    });

    const getReq = httpMock.expectOne('/api/tasks/4/comments');
    expect(getReq.request.method).toBe('GET');
    getReq.flush([{ id: 1, taskId: 4, userId: 2, authorName: 'Ada', message: 'Hi', createdAt: '2026-12-10T10:00:00Z' }]);

    service.addComment(4, 'Progress note').subscribe((created) => {
      expect(created.message).toBe('Progress note');
    });

    const postReq = httpMock.expectOne('/api/tasks/4/comments');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual({ message: 'Progress note' });
    postReq.flush({ id: 2, taskId: 4, userId: 2, authorName: 'Ada', message: 'Progress note', createdAt: '2026-12-10T10:01:00Z' });
  });
});
