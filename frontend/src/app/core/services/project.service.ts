import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ProjectBoard } from '../models/board.models';
import { PagedResult } from '../models/pagination.model';
import {
  AddProjectMemberRequest,
  CreateProjectRequest,
  ProjectDetail,
  ProjectMember,
  ProjectSummary,
  UpdateProjectRequest
} from '../models/project.models';
import { ApiService } from './api.service';

@Injectable({
  providedIn: 'root'
})
export class ProjectService {
  private readonly api = inject(ApiService);

  getProjects(
    search = '',
    status = '',
    page = 1,
    pageSize = 20
  ): Observable<PagedResult<ProjectSummary>> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());

    const trimmedSearch = search.trim();
    if (trimmedSearch.length > 0) {
      params = params.set('search', trimmedSearch);
    }

    if (status) {
      params = params.set('status', status);
    }

    return this.api.get<PagedResult<ProjectSummary>>('/projects', params);
  }

  getProjectById(id: number): Observable<ProjectDetail> {
    return this.api.get<ProjectDetail>(`/projects/${id}`);
  }

  createProject(request: CreateProjectRequest): Observable<ProjectDetail> {
    return this.api.post<CreateProjectRequest, ProjectDetail>('/projects', request);
  }

  updateProject(id: number, request: UpdateProjectRequest): Observable<ProjectDetail> {
    return this.api.put<UpdateProjectRequest, ProjectDetail>(`/projects/${id}`, request);
  }

  deleteProject(id: number): Observable<void> {
    return this.api.delete<void>(`/projects/${id}`);
  }

  getMembers(projectId: number): Observable<ProjectMember[]> {
    return this.api.get<ProjectMember[]>(`/projects/${projectId}/members`);
  }

  getProjectBoard(projectId: number, assignedTo?: number | null): Observable<ProjectBoard> {
    let params = new HttpParams();
    if (assignedTo) {
      params = params.set('assignedTo', assignedTo.toString());
    }
    return this.api.get<ProjectBoard>(`/projects/${projectId}/board`, params);
  }

  addMember(projectId: number, userId: number): Observable<ProjectMember> {
    return this.api.post<AddProjectMemberRequest, ProjectMember>(`/projects/${projectId}/members`, {
      userId
    });
  }

  removeMember(projectId: number, userId: number): Observable<void> {
    return this.api.delete<void>(`/projects/${projectId}/members/${userId}`);
  }
}
