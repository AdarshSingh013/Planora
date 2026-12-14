import { HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import {
  EMPTY,
  Observable,
  Subscription,
  catchError,
  concat,
  filter,
  finalize,
  interval,
  of,
  switchMap,
  tap,
  throwError
} from 'rxjs';
import {
  NotificationItem,
  NotificationsFeedResponse
} from '../models/notification.models';
import { ApiService } from './api.service';
import { AuthService } from './auth.service';

@Injectable({
  providedIn: 'root'
})
export class NotificationService {
  static readonly POLL_INTERVAL_MS = 60_000;

  private readonly api = inject(ApiService);
  private readonly authService = inject(AuthService);

  readonly notifications = signal<NotificationItem[]>([]);
  readonly unreadCount = signal<number>(0);
  readonly loading = signal<boolean>(false);
  readonly error = signal<string | null>(null);
  private readonly markingIds = signal<ReadonlySet<number>>(new Set());

  private pollingSubscription: Subscription | null = null;

  isMarking(id: number): boolean {
    return this.markingIds().has(id);
  }

  fetchNotifications(page = 1, pageSize = 20): Observable<NotificationsFeedResponse> {
    this.loading.set(true);
    this.error.set(null);

    const params = new HttpParams()
      .set('page', String(page))
      .set('pageSize', String(pageSize));

    return this.api.get<NotificationsFeedResponse>('/notifications', params).pipe(
      tap((response) => {
        this.notifications.set(response.items);
        this.unreadCount.set(response.unreadCount);
      }),
      catchError((err: Error) => {
        this.error.set(err.message);
        return throwError(() => err);
      }),
      finalize(() => this.loading.set(false))
    );
  }

  markAsRead(notificationId: number): Observable<NotificationItem> {
    if (this.markingIds().has(notificationId)) {
      return EMPTY;
    }

    const existing = this.notifications().find((item) => item.id === notificationId);
    if (existing?.isRead) {
      return EMPTY;
    }

    this.markingIds.update((set) => {
      const next = new Set(set);
      next.add(notificationId);
      return next;
    });

    return this.api.patch<Record<string, never>, NotificationItem>(`/notifications/${notificationId}/read`, {}).pipe(
      tap((updated) => {
        let decremented = false;
        this.notifications.update((items) =>
          items.map((item) => {
            if (item.id !== notificationId) {
              return item;
            }
            if (!item.isRead && updated.isRead) {
              decremented = true;
            }
            return updated;
          })
        );

        if (decremented) {
          this.unreadCount.update((count) => Math.max(0, count - 1));
        }
      }),
      finalize(() => {
        this.markingIds.update((set) => {
          const next = new Set(set);
          next.delete(notificationId);
          return next;
        });
      })
    );
  }

  startPolling(): void {
    if (this.pollingSubscription && !this.pollingSubscription.closed) {
      return;
    }

    this.pollingSubscription = concat(
      of(0),
      interval(NotificationService.POLL_INTERVAL_MS)
    )
      .pipe(
        filter(() => this.authService.isAuthenticated()),
        switchMap(() =>
          this.fetchNotifications().pipe(
            catchError(() => EMPTY)
          )
        )
      )
      .subscribe();
  }

  stopPolling(): void {
    this.pollingSubscription?.unsubscribe();
    this.pollingSubscription = null;
  }

  reset(): void {
    this.notifications.set([]);
    this.unreadCount.set(0);
    this.loading.set(false);
    this.error.set(null);
    this.markingIds.set(new Set());
  }
}
