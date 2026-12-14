import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ProjectService } from './project.service';

describe('ProjectService', () => {
  let service: ProjectService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(ProjectService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('sends search and status filters when listing projects', () => {
    service.getProjects('alpha', 'Active', 1, 10).subscribe();

    const req = httpMock.expectOne('/api/projects?page=1&pageSize=10&search=alpha&status=Active');
    expect(req.request.method).toBe('GET');
    req.flush({ items: [], page: 1, pageSize: 10, totalCount: 0 });
  });

  it('adds and removes project members', () => {
    service.addMember(7, 12).subscribe();
    const addReq = httpMock.expectOne('/api/projects/7/members');
    expect(addReq.request.method).toBe('POST');
    expect(addReq.request.body).toEqual({ userId: 12 });
    addReq.flush({});

    service.removeMember(7, 12).subscribe();
    const delReq = httpMock.expectOne('/api/projects/7/members/12');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null);
  });
});
