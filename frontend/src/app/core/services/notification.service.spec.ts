import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { apiErrorInterceptor } from '../interceptors/api-error.interceptor';
import { AuthService } from './auth.service';
import { NotificationService } from './notification.service';

describe('NotificationService', () => {
  let service: NotificationService;
  let httpMock: HttpTestingController;
  let authenticated = true;

  beforeEach(() => {
    vi.useFakeTimers();
    authenticated = true;

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => authenticated
          }
        }
      ]
    });

    service = TestBed.inject(NotificationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    service.stopPolling();
    httpMock.verify();
    vi.useRealTimers();
  });

  it('loads notifications, updates unread count on markAsRead, and deduplicates concurrent mark requests', () => {
    service.fetchNotifications().subscribe();
    httpMock.expectOne('/api/notifications?page=1&pageSize=20').flush({
      items: [
        {
          id: 5,
          userId: 2,
          taskId: 12,
          taskTitle: 'Wire Bell UI',
          projectId: 3,
          projectName: 'TaskFlow',
          message: 'PM assigned you to task "Wire Bell UI".',
          type: 'TaskAssigned',
          isRead: false,
          reminderForDate: null,
          createdAt: '2026-12-10T12:00:00Z'
        }
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      unreadCount: 1
    });

    expect(service.unreadCount()).toBe(1);
    expect(service.notifications().length).toBe(1);

    // Trigger two rapid markAsRead calls -> only 1 PATCH should be emitted
    service.markAsRead(5).subscribe();
    service.markAsRead(5).subscribe();

    const patchReq = httpMock.expectOne('/api/notifications/5/read');
    patchReq.flush({
      id: 5,
      userId: 2,
      taskId: 12,
      taskTitle: 'Wire Bell UI',
      projectId: 3,
      projectName: 'TaskFlow',
      message: 'PM assigned you to task "Wire Bell UI".',
      type: 'TaskAssigned',
      isRead: true,
      reminderForDate: null,
      createdAt: '2026-12-10T12:00:00Z'
    });

    expect(service.unreadCount()).toBe(0);
    expect(service.notifications()[0].isRead).toBe(true);
  });

  it('polls every 60 seconds without creating duplicate subscriptions', () => {
    service.startPolling();
    service.startPolling(); // calling twice must NOT start a second timer

    httpMock.expectOne('/api/notifications?page=1&pageSize=20').flush({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      unreadCount: 0
    });

    vi.advanceTimersByTime(60_000);
    httpMock.expectOne('/api/notifications?page=1&pageSize=20').flush({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      unreadCount: 0
    });

    service.stopPolling();
    vi.advanceTimersByTime(60_000);
    httpMock.expectNone('/api/notifications?page=1&pageSize=20');
  });
});
