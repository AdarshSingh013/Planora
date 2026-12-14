import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../models/pagination.model';
import {
  CreateTaskRequest,
  TaskDetail,
  TaskFilterParams,
  TaskItemStatus,
  TaskSummary,
  UpdateTaskRequest,
  UpdateTaskStatusRequest
} from '../models/task.models';
import { ApiService } from './api.service';

@Injectable({
  providedIn: 'root'
})
export class TaskService {
  private readonly api = inject(ApiService);

  getTasks(filters: TaskFilterParams = {}): Observable<PagedResult<TaskSummary>> {
    let params = new HttpParams()
      .set('page', (filters.page ?? 1).toString())
      .set('pageSize', (filters.pageSize ?? 20).toString());

    const trimmedSearch = filters.search?.trim();
    if (trimmedSearch) {
      params = params.set('search', trimmedSearch);
    }
    if (filters.projectId) {
      params = params.set('projectId', filters.projectId.toString());
    }
    if (filters.status) {
      params = params.set('status', filters.status);
    }
    if (filters.priority) {
      params = params.set('priority', filters.priority);
    }
    if (filters.assignedTo) {
      params = params.set('assignedTo', filters.assignedTo.toString());
    }
    if (filters.dueFrom) {
      params = params.set('dueFrom', filters.dueFrom);
    }
    if (filters.dueTo) {
      params = params.set('dueTo', filters.dueTo);
    }

    return this.api.get<PagedResult<TaskSummary>>('/tasks', params);
  }

  getTaskById(id: number): Observable<TaskDetail> {
    return this.api.get<TaskDetail>(`/tasks/${id}`);
  }

  createTask(request: CreateTaskRequest): Observable<TaskDetail> {
    return this.api.post<CreateTaskRequest, TaskDetail>('/tasks', request);
  }

  updateTask(id: number, request: UpdateTaskRequest): Observable<TaskDetail> {
    return this.api.put<UpdateTaskRequest, TaskDetail>(`/tasks/${id}`, request);
  }

  updateTaskStatus(id: number, status: TaskItemStatus): Observable<TaskDetail> {
    return this.api.patch<UpdateTaskStatusRequest, TaskDetail>(`/tasks/${id}/status`, { status });
  }

  deleteTask(id: number): Observable<void> {
    return this.api.delete<void>(`/tasks/${id}`);
  }
}
