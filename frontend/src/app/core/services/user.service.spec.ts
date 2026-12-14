import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UserService } from './user.service';

describe('UserService', () => {
  let service: UserService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(UserService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests paginated users with search query', () => {
    service.getUsers('alice', 2, 10).subscribe((res) => {
      expect(res.totalCount).toBe(1);
    });

    const req = httpMock.expectOne('/api/users?page=2&pageSize=10&search=alice');
    expect(req.request.method).toBe('GET');
    req.flush({ items: [], page: 2, pageSize: 10, totalCount: 1 });
  });

  it('calls PATCH endpoints for role and status updates', () => {
    service.updateRole(5, 'ProjectManager').subscribe();
    const roleReq = httpMock.expectOne('/api/users/5/role');
    expect(roleReq.request.method).toBe('PATCH');
    expect(roleReq.request.body).toEqual({ role: 'ProjectManager' });
    roleReq.flush({});

    service.updateStatus(5, false).subscribe();
    const statusReq = httpMock.expectOne('/api/users/5/status');
    expect(statusReq.request.method).toBe('PATCH');
    expect(statusReq.request.body).toEqual({ isActive: false });
    statusReq.flush({});
  });
});
