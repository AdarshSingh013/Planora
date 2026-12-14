import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  DashboardSummary,
  ProjectProgressItem,
  RecentActivityItem,
  TaskStatistics
} from '../models/dashboard.models';
import { ApiService } from './api.service';

@Injectable({
  providedIn: 'root'
})
export class DashboardService {
  private readonly api = inject(ApiService);

  getSummary(): Observable<DashboardSummary> {
    return this.api.get<DashboardSummary>('/dashboard/summary');
  }

  getProjectProgress(): Observable<ProjectProgressItem[]> {
    return this.api.get<ProjectProgressItem[]>('/dashboard/project-progress');
  }

  getTaskStatistics(): Observable<TaskStatistics> {
    return this.api.get<TaskStatistics>('/dashboard/task-statistics');
  }

  getRecentActivity(limit = 10): Observable<RecentActivityItem[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.api.get<RecentActivityItem[]>('/dashboard/recent-activity', params);
  }
}
