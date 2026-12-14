import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { UserProfile, UserRole } from '../models/auth.models';
import { PagedResult } from '../models/pagination.model';
import { UpdateUserRoleRequest, UpdateUserStatusRequest, UserListItem } from '../models/user.models';
import { ApiService } from './api.service';

@Injectable({
  providedIn: 'root'
})
export class UserService {
  private readonly api = inject(ApiService);

  getUsers(search = '', page = 1, pageSize = 20): Observable<PagedResult<UserListItem>> {
    let params = new HttpParams()
      .set('page', page.toString())
      .set('pageSize', pageSize.toString());

    const trimmed = search.trim();
    if (trimmed.length > 0) {
      params = params.set('search', trimmed);
    }

    return this.api.get<PagedResult<UserListItem>>('/users', params);
  }

  updateRole(userId: number, role: UserRole): Observable<UserProfile> {
    return this.api.patch<UpdateUserRoleRequest, UserProfile>(`/users/${userId}/role`, { role });
  }

  updateStatus(userId: number, isActive: boolean): Observable<UserProfile> {
    return this.api.patch<UpdateUserStatusRequest, UserProfile>(`/users/${userId}/status`, { isActive });
  }
}
