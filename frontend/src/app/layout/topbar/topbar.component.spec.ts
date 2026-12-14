import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { apiErrorInterceptor } from '../../core/interceptors/api-error.interceptor';
import { AuthService } from '../../core/services/auth.service';
import { TopbarComponent } from './topbar.component';

describe('TopbarComponent', () => {
  let fixture: ComponentFixture<TopbarComponent>;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TopbarComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            currentUser: signal({
              id: 2,
              fullName: 'Member One',
              email: 'm1@taskflow.local',
              role: 'TeamMember',
              isActive: true,
              createdAt: '2026-12-01T00:00:00Z'
            }),
            isAuthenticated: () => true,
            logout: vi.fn()
          }
        }
      ]
    }).compileComponents();

    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(TopbarComponent);
    httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    fixture.destroy();
    httpMock.verify();
  });

  it('displays unread count, marks notifications read, and navigates to task on click', () => {
    httpMock.expectOne('/api/notifications?page=1&pageSize=20').flush({
      items: [
        {
          id: 9,
          userId: 2,
          taskId: 42,
          taskTitle: 'Audit Permissions',
          projectId: 3,
          projectName: 'Core',
          message: 'PM assigned you to task "Audit Permissions".',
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

    fixture.detectChanges();

    const badge = fixture.nativeElement.querySelector('[data-testid="unread-count"]');
    expect(badge?.textContent?.trim()).toContain('1');

    // Open notification panel
    const bellBtn = fixture.nativeElement.querySelector('button[aria-label="Notifications"]') as HTMLButtonElement;
    bellBtn.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Audit Permissions');

    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const notifItem = fixture.nativeElement.querySelector('.tf-notif-item') as HTMLElement;
    notifItem.click();

    httpMock.expectOne('/api/notifications/9/read').flush({
      id: 9,
      userId: 2,
      taskId: 42,
      taskTitle: 'Audit Permissions',
      projectId: 3,
      projectName: 'Core',
      message: 'PM assigned you to task "Audit Permissions".',
      type: 'TaskAssigned',
      isRead: true,
      reminderForDate: null,
      createdAt: '2026-12-10T12:00:00Z'
    });

    fixture.detectChanges();

    expect(navigateSpy).toHaveBeenCalledWith(['/tasks', 42]);
    expect(fixture.nativeElement.querySelector('[data-testid="unread-count"]')).toBeNull();
  });

  it('renders empty and error states in notification panel', () => {
    httpMock
      .expectOne('/api/notifications?page=1&pageSize=20')
      .flush({ detail: 'Failed to load.' }, { status: 500, statusText: 'Error' });

    const bellBtn = fixture.nativeElement.querySelector('button[aria-label="Notifications"]') as HTMLButtonElement;
    bellBtn.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Failed to load.');

    // Retry returns empty list
    const retryBtn = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find((b) => b.textContent?.trim() === 'Retry');
    retryBtn?.click();

    httpMock.expectOne('/api/notifications?page=1&pageSize=20').flush({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      unreadCount: 0
    });

    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain("You're all caught up");
  });
});
